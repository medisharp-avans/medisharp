using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Repositories;
using Server.Repositories.InterFaces;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Integratietests voor CreateWithReferralAsync.
    /// HasOverlapAsync en IsWithinAvailabilityAsync zitten niet meer in AppointmentRepository;
    /// die worden getest in PlanningRepositoryAvailabilityTests.
    /// Gebruikt de seed: specialist 1 (KNO), patiënt 2 en huisarts 1.
    /// </summary>
    [TestClass]
    public class AppointmentRepositoryPlanningTests : DatabaseTestBase
    {
        private static readonly DateTime Start = new(2027, 1, 12, 10, 0, 0);
        private static readonly DateTime End = new(2027, 1, 12, 11, 0, 0);

        private AppointmentRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestInitialize]
        public async Task CreateSut()
        {
            _sut = new AppointmentRepository(DbContext);
        }

        private static CreateAppointmentDTO AppointmentDto(int specialistId = 1) => AppointmentDto(Start, End, specialistId);

        private static CreateAppointmentDTO AppointmentDto(DateTime start, DateTime end, int specialistId = 1) => new()
        {
            PatientId = 2,
            SpecialistId = specialistId,
            StartTime = start,
            EndTime = end
        };

        private static CreateReferralRequestDTO ReferralDto() => new()
        {
            PatientId = 2,
            GeneralPractitionerId = 1,
            Specialism = Specialism.KNO,
            Reason = "Oorpijn",
            Urgency = ReferralUrgency.Regulier,
            TreatmentCode = "KNO002"
        };

        private static async Task<int> CountReferralsAsync() =>
            Convert.ToInt32((await TestDatabase.QueryAsync("SELECT COUNT(*) FROM Referrals")).Rows[0][0]);

        [TestMethod]
        public async Task CreateWithReferralAsync_ValidDtos_StoresAppointmentLinkedToNewReferral()
        {
            var referralsBefore = await CountReferralsAsync();

            var result = await _sut.CreateWithReferralAsync(AppointmentDto(), ReferralDto());

            Assert.IsGreaterThan(0, result.Id);
            Assert.AreEqual(referralsBefore + 1, await CountReferralsAsync());

            var rows = await TestDatabase.QueryAsync(@"
                SELECT r.Status, r.TreatmentCode, r.PatientId
                FROM Appointments a JOIN Referrals r ON r.Id = a.ReferralId
                WHERE a.Id = @id", new SqlParameter("@id", result.Id));

            Assert.HasCount(1, rows.Rows);
            Assert.AreEqual("Ingepland", rows.Rows[0]["Status"]);
            Assert.AreEqual("KNO002", rows.Rows[0]["TreatmentCode"]);
            Assert.AreEqual(2, rows.Rows[0]["PatientId"]);
        }

        [TestMethod]
        public async Task CreateWithReferralAsync_ValidDtos_StoresAppointmentSpecialistAndTimes()
        {
            var result = await _sut.CreateWithReferralAsync(AppointmentDto(), ReferralDto());

            var rows = await TestDatabase.QueryAsync(
                "SELECT SpecialistId, StartTime, EndTime FROM Appointments WHERE Id = @id",
                new SqlParameter("@id", result.Id));

            Assert.AreEqual(1, rows.Rows[0]["SpecialistId"]);
            Assert.AreEqual(Start, rows.Rows[0]["StartTime"]);
            Assert.AreEqual(End, rows.Rows[0]["EndTime"]);
        }

        [TestMethod]
        public async Task CreateWithReferralAsync_SameSlotTwice_ThrowsSlotUnavailableAndCreatesNoReferral()
        {
            await _sut.CreateWithReferralAsync(AppointmentDto(), ReferralDto());
            var referralsBefore = await CountReferralsAsync();

            // Verse context: de mislukte entiteiten van een eerdere poging blijven anders getrackt
            await using var context = TestDatabase.CreateDbContext();
            var second = new AppointmentRepository(context);

            var exception = await Assert.ThrowsAsync<SlotUnavailableException>(
                () => second.CreateWithReferralAsync(AppointmentDto(), ReferralDto()));

            Assert.Contains("Dit tijdslot is niet meer beschikbaar", exception.Message);
            Assert.AreEqual(referralsBefore, await CountReferralsAsync(), "Er is een wees-verwijzing achtergebleven.");
        }

        [TestMethod]
        public async Task CreateWithReferralAsync_OverlapWithOtherStartTime_ThrowsSlotUnavailable()
        {
            await _sut.CreateWithReferralAsync(AppointmentDto(), ReferralDto());

            await using var context = TestDatabase.CreateDbContext();
            var second = new AppointmentRepository(context);
            var overlapping = AppointmentDto(Start.AddMinutes(30), End.AddMinutes(30));

            await Assert.ThrowsAsync<SlotUnavailableException>(
                () => second.CreateWithReferralAsync(overlapping, ReferralDto()));
            Assert.AreEqual(1, await CountAppointmentsAsync(1));
        }

        [TestMethod]
        public async Task CreateWithReferralAsync_BackToBack_IsAllowed()
        {
            await _sut.CreateWithReferralAsync(AppointmentDto(), ReferralDto());

            await using var context = TestDatabase.CreateDbContext();
            await new AppointmentRepository(context).CreateWithReferralAsync(
                AppointmentDto(End, End.AddHours(1)), ReferralDto());

            Assert.AreEqual(2, await CountAppointmentsAsync(1));
        }

        [TestMethod]
        public async Task CreateWithReferralAsync_CancelledAppointmentDoesNotBlockTheTime()
        {
            var cancelled = await _sut.CreateWithReferralAsync(AppointmentDto(), ReferralDto());
            cancelled.Status = AppointmentStatus.Geannuleerd;
            await DbContext.SaveChangesAsync();

            await using var context = TestDatabase.CreateDbContext();
            await new AppointmentRepository(context).CreateWithReferralAsync(
                AppointmentDto(Start.AddMinutes(30), End.AddMinutes(30)), ReferralDto());

            // Only the new booking is active; the cancelled one is still stored.
            Assert.AreEqual(1, await CountAppointmentsAsync(1));
        }

        [TestMethod]
        public async Task CreateForReferralAsync_Overlap_ThrowsAndKeepsTheReferralOpen()
        {
            await _sut.CreateWithReferralAsync(AppointmentDto(), ReferralDto());
            await using var context = TestDatabase.CreateDbContext();
            var referral = await SaveOpenReferralAsync(context);

            await Assert.ThrowsAsync<SlotUnavailableException>(() => new AppointmentRepository(context)
                .CreateForReferralAsync(referral, Slot(Start.AddMinutes(30), End.AddMinutes(30))));

            Assert.AreEqual("Open", referral.Status);
            Assert.AreEqual(EntityState.Unchanged, context.Entry(referral).State);
            var stored = await TestDatabase.QueryAsync("SELECT Status FROM Referrals WHERE Id = @id",
                new SqlParameter("@id", referral.Id));
            Assert.AreEqual("Open", stored.Rows[0][0]);
        }

        /// <summary>
        /// A manual and an automatic booking that overlap (09:00-10:00 and 09:30-10:30, different start times)
        /// arrive at the same moment. Exactly one may be saved, on every try.
        /// </summary>
        [TestMethod]
        public async Task ManualAndAutomaticBookingAtTheSameMoment_OnlyOneIsSaved()
        {
            const int rounds = 10;
            for (var round = 0; round < rounds; round++)
            {
                var day = Start.Date.AddDays(round * 7);
                await using var manualContext = TestDatabase.CreateDbContext();
                await using var automaticContext = TestDatabase.CreateDbContext();
                var referral = await SaveOpenReferralAsync(automaticContext);
                var manual = new AppointmentRepository(manualContext);
                var automatic = new AppointmentRepository(automaticContext);
                using var go = new ManualResetEventSlim();

                var results = await Task.WhenAll(
                    TryAsync(() => { go.Wait(); return manual.CreateWithReferralAsync(
                        AppointmentDto(day.AddHours(9), day.AddHours(10)), ReferralDto()); }),
                    TryAsync(() => { go.Wait(); return automatic.CreateForReferralAsync(
                        referral, Slot(day.AddHours(9).AddMinutes(30), day.AddHours(10).AddMinutes(30))); }),
                    Task.Run(async () => { await Task.Delay(50); go.Set(); return true; }));

                Assert.AreEqual(1, results.Take(2).Count(saved => saved), $"Round {round}: expected exactly one booking.");
            }

            Assert.AreEqual(rounds, await CountAppointmentsAsync(1));
            Assert.AreEqual(0, await CountOverlapsAsync(1));
        }

        [TestMethod]
        public async Task TwoAutomaticBookingsAtTheSameMoment_OnlyOneIsSaved()
        {
            const int rounds = 10;
            for (var round = 0; round < rounds; round++)
            {
                var day = Start.Date.AddDays(round * 7);
                await using var firstContext = TestDatabase.CreateDbContext();
                await using var secondContext = TestDatabase.CreateDbContext();
                var firstReferral = await SaveOpenReferralAsync(firstContext);
                var secondReferral = await SaveOpenReferralAsync(secondContext);
                using var go = new ManualResetEventSlim();

                var results = await Task.WhenAll(
                    TryAsync(() => { go.Wait(); return new AppointmentRepository(firstContext).CreateForReferralAsync(
                        firstReferral, Slot(day.AddHours(13), day.AddHours(14))); }),
                    TryAsync(() => { go.Wait(); return new AppointmentRepository(secondContext).CreateForReferralAsync(
                        secondReferral, Slot(day.AddHours(13).AddMinutes(15), day.AddHours(14).AddMinutes(15))); }),
                    Task.Run(async () => { await Task.Delay(50); go.Set(); return true; }));

                Assert.AreEqual(1, results.Take(2).Count(saved => saved), $"Round {round}: expected exactly one booking.");
            }

            Assert.AreEqual(0, await CountOverlapsAsync(1));
        }

        private static SpecialistAppointmentDTO Slot(DateTime start, DateTime end) =>
            new() { SpecialistId = 1, StartTime = start, EndTime = end };

        private static async Task<Referral> SaveOpenReferralAsync(AppDbContext context)
        {
            var referral = new Referral
            {
                PatientId = 2,
                GeneralPractitionerId = 1,
                Specialism = Specialism.KNO,
                Reason = "Oorpijn",
                TreatmentCode = "KNO002",
                Status = "Open"
            };
            context.Referrals.Add(referral);
            await context.SaveChangesAsync();
            return referral;
        }

        // Runs the booking on its own thread so both requests really run at the same time.
        private static Task<bool> TryAsync(Func<Task> booking) => Task.Run(async () =>
        {
            try
            {
                await booking();
                return true;
            }
            catch (SlotUnavailableException)
            {
                return false;
            }
        });

        private static async Task<int> CountAppointmentsAsync(int specialistId) =>
            Convert.ToInt32((await TestDatabase.QueryAsync(
                "SELECT COUNT(*) FROM Appointments WHERE SpecialistId = @id AND Status <> 'Geannuleerd'",
                new SqlParameter("@id", specialistId))).Rows[0][0]);

        private static async Task<int> CountOverlapsAsync(int specialistId) =>
            Convert.ToInt32((await TestDatabase.QueryAsync("""
                SELECT COUNT(*) FROM Appointments a JOIN Appointments b
                  ON a.SpecialistId = b.SpecialistId AND a.Id < b.Id
                 AND a.StartTime < b.EndTime AND a.EndTime > b.StartTime
                WHERE a.SpecialistId = @id AND a.Status <> 'Geannuleerd' AND b.Status <> 'Geannuleerd'
                """, new SqlParameter("@id", specialistId))).Rows[0][0]);
    }
}