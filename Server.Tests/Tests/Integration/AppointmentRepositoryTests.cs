using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models.DTO.Requests;
using Server.Repositories;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Integratietests voor het opslaan van vervolgafspraken.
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

            // Verse context: de mislukte entiteiten van een eerdere poging blijven anders getrackt
            await using var context = TestDatabase.CreateDbContext();
            var second = new AppointmentRepository(context);

            var exception = await Assert.ThrowsAsync<SlotUnavailableException>(
                () => second.CreateAsync(AppointmentDto()));

            Assert.Contains("Dit tijdslot is niet meer beschikbaar", exception.Message);
            Assert.AreEqual(referralsBefore, await CountReferralsAsync(), "Er is een wees-verwijzing achtergebleven.");
        }
    }
}
