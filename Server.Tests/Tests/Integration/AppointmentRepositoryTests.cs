
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Repositories;
using Server.Repositories.InterFaces;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Utils;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Integratietests voor CreateWithReferralAsync en GetAppointmentsForSpecialistAsync.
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

        private static CreateAppointmentDTO AppointmentDto(int specialistId = 1) => new()
        {
            PatientId = 2,
            SpecialistId = specialistId,
            StartTime = Start,
            EndTime = End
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

        #region CreateWithReferralAsync tests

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

            await using var context = TestDatabase.CreateDbContext();
            var second = new AppointmentRepository(context);

            var exception = await Assert.ThrowsAsync<SlotUnavailableException>(
                () => second.CreateWithReferralAsync(AppointmentDto(), ReferralDto()));

            Assert.Contains("Dit tijdslot is niet meer beschikbaar", exception.Message);
            Assert.AreEqual(referralsBefore, await CountReferralsAsync(), "Er is een wees-verwijzing achtergebleven.");
        }

        #endregion

        #region GetAppointmentsForSpecialistAsync tests


        [TestMethod]
        public async Task GetAppointmentsForSpecialistAsync_ExistingAppointments_ReturnsOnlyAppointmentsForSpecialistAndDateInOrder()
        {
            var morningLocal = new DateTime(2027, 1, 12, 9, 0, 0);
            var tenLocal = new DateTime(2027, 1, 12, 10, 0, 0);
            var elevenLocal = new DateTime(2027, 1, 12, 11, 0, 0);
            var nextDayTenLocal = new DateTime(2027, 1, 13, 10, 0, 0);
            var nextDayElevenLocal = new DateTime(2027, 1, 13, 11, 0, 0);

            await _sut.CreateWithReferralAsync(
                new CreateAppointmentDTO
                {
                    PatientId = 2,
                    SpecialistId = 1,
                    StartTime = ConvertDateTimeTo.UtcTime(tenLocal),
                    EndTime = ConvertDateTimeTo.UtcTime(elevenLocal)
                },
                ReferralDto());

            await _sut.CreateWithReferralAsync(
                new CreateAppointmentDTO
                {
                    PatientId = 2,
                    SpecialistId = 1,
                    StartTime = ConvertDateTimeTo.UtcTime(morningLocal),
                    EndTime = ConvertDateTimeTo.UtcTime(tenLocal)
                },
                ReferralDto());

            await _sut.CreateWithReferralAsync(
                new CreateAppointmentDTO
                {
                    PatientId = 2,
                    SpecialistId = 1,
                    StartTime = ConvertDateTimeTo.UtcTime(nextDayTenLocal),
                    EndTime = ConvertDateTimeTo.UtcTime(nextDayElevenLocal)
                },
                ReferralDto());

            var result = await _sut.GetAppointmentsForSpecialistAsync(
                1,
                new DateOnly(2027, 1, 12));

            Assert.AreEqual(2, result.Count);
            Assert.AreEqual(morningLocal, result[0].StartTime);
            Assert.AreEqual(tenLocal, result[1].StartTime);
        }


        [TestMethod]
        public async Task GetAppointmentsForSpecialistAsync_ExistingAppointment_ReturnsPatientAndUser()
        {
            await _sut.CreateWithReferralAsync(AppointmentDto(), ReferralDto());

            var result = await _sut.GetAppointmentsForSpecialistAsync(
                1,
                new DateOnly(2027, 1, 12));

            Assert.HasCount(1, result);
            Assert.IsNotNull(result[0].Patient);
            Assert.IsNotNull(result[0].Patient.User);

            var patient = await DbContext.Set<Patient>()
                .Include(p => p.User)
                .SingleAsync(p => p.Id == 2);

            Assert.AreEqual(patient.User.FullName, result[0].Patient.User.FullName);
        }

        [TestMethod]
        public async Task GetAppointmentsForSpecialistAsync_NoAppointments_ReturnsEmptyList()
        {
            var result = await _sut.GetAppointmentsForSpecialistAsync(
                1,
                new DateOnly(2035, 6, 15));

            Assert.IsNotNull(result);
            Assert.AreEqual(0, result.Count);
        }

        #endregion
    }
}
