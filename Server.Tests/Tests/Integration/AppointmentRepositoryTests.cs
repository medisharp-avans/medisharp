using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Repositories;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Utils;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Integratietests voor het opslaan van vervolgafspraken en GetAppointmentsForSpecialistAsync.
    /// HasOverlapAsync en IsWithinAvailabilityAsync zitten niet meer in AppointmentRepository;
    /// die worden getest in PlanningRepositoryAvailabilityTests.
    /// Gebruikt de seed: specialist 1 (KNO) en patiënt 2.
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
        public void CreateSut()
        {
            _sut = new AppointmentRepository(DbContext);
        }

        private static CreateAppointmentDTO AppointmentDto(int specialistId = 1) => new()
        {
            PatientId = 2,
            SpecialistId = specialistId,
            StartTime = Start,
            EndTime = End,
            TreatmentCode = "KNO002"
        };

        private static async Task<int> CountReferralsAsync() =>
            Convert.ToInt32((await TestDatabase.QueryAsync("SELECT COUNT(*) FROM Referrals")).Rows[0][0]);

        #region CreateAsync tests

        [TestMethod]
        public async Task CreateAsync_StoresFollowUpWithCodeAndWithoutReferral()
        {
            var referralsBefore = await CountReferralsAsync();
            var result = await _sut.CreateAsync(AppointmentDto());

            var stored = await DbContext.Appointments.AsNoTracking().SingleAsync(a => a.Id == result.Id);
            Assert.AreEqual(1, stored.SpecialistId);
            Assert.AreEqual(Start, stored.StartTime);
            Assert.AreEqual(End, stored.EndTime);
            Assert.IsFalse(stored.IsAutoScheduled);
            Assert.AreEqual("KNO002", stored.TreatmentCode);
            Assert.IsNull(stored.ReferralId);
            Assert.AreEqual(referralsBefore, await CountReferralsAsync());
        }

        [TestMethod]
        public async Task CreateAsync_SameSlotTwice_ThrowsSlotUnavailableAndCreatesNoReferral()
        {
            await _sut.CreateAsync(AppointmentDto());
            var referralsBefore = await CountReferralsAsync();

            await using var context = TestDatabase.CreateDbContext();
            var second = new AppointmentRepository(context);

            var exception = await Assert.ThrowsAsync<SlotUnavailableException>(
                () => second.CreateAsync(AppointmentDto()));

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

            await _sut.CreateAsync(
                new CreateAppointmentDTO
                {
                    PatientId = 2,
                    TreatmentCode = "KNO002",
                    SpecialistId = 1,
                    StartTime = ConvertDateTimeTo.UtcTime(tenLocal),
                    EndTime = ConvertDateTimeTo.UtcTime(elevenLocal)
                });

            await _sut.CreateAsync(
                new CreateAppointmentDTO
                {
                    PatientId = 2,
                    TreatmentCode = "KNO002",
                    SpecialistId = 1,
                    StartTime = ConvertDateTimeTo.UtcTime(morningLocal),
                    EndTime = ConvertDateTimeTo.UtcTime(tenLocal)
                });

            await _sut.CreateAsync(
                new CreateAppointmentDTO
                {
                    PatientId = 2,
                    TreatmentCode = "KNO002",
                    SpecialistId = 1,
                    StartTime = ConvertDateTimeTo.UtcTime(nextDayTenLocal),
                    EndTime = ConvertDateTimeTo.UtcTime(nextDayElevenLocal)
                });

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
            await _sut.CreateAsync(AppointmentDto());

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
