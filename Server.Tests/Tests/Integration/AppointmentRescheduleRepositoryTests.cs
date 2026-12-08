using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models.Enums;
using Server.Repositories;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Integration tests for saving a rescheduled appointment (AFS-04b) against the test database.
    /// The unique index on (SpecialistId, StartTime) is the last safety net when two people take the same slot at once.
    /// </summary>
    [TestClass]
    public class AppointmentRescheduleRepositoryTests : DatabaseTestBase
    {
        private const string Jan = "Jan Jansen";
        private const string Piet = "Piet Pietersen";
        private const string DeVries = "Dr. De Vries";

        private static readonly DateTime OldStart = new(2027, 1, 12, 10, 0, 0);
        private static readonly DateTime NewStart = new(2027, 1, 19, 11, 0, 0);

        private AppointmentRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

        [TestInitialize]
        public void CreateSut() => _sut = new AppointmentRepository(DbContext);

        private static async Task<(DateTime Start, DateTime End)> TimesAsync(int id)
        {
            var row = (await TestDatabase.QueryAsync("SELECT StartTime, EndTime FROM Appointments WHERE Id = @id",
                new SqlParameter("@id", id))).Rows[0];
            return ((DateTime)row["StartTime"], (DateTime)row["EndTime"]);
        }

        private async Task MoveAsync(int id, DateTime newStart)
        {
            var appointment = await _sut.GetForChangeAsync(id);
            var duration = appointment!.EndTime - appointment.StartTime;
            appointment.StartTime = newStart;
            appointment.EndTime = newStart + duration;
            await _sut.SaveChangesAsync();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_1")]
        public async Task SaveReschedule_FreeSlot_StoresNewTimesAndFreesOldSlot()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);

            await MoveAsync(id, NewStart);

            Assert.AreEqual((NewStart, NewStart.AddHours(1)), await TimesAsync(id));
            Assert.AreEqual(0, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, OldStart));

            // Het oude tijdslot is weer vrij voor een andere patiënt.
            var other = await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, OldStart);
            Assert.IsGreaterThan(0, other);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_2_1")]
        public async Task SaveReschedule_SlotTakenAtTheSameMoment_ThrowsAndKeepsOriginalAppointment()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);
            // Iemand anders boekt het gekozen tijdslot net eerder.
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, NewStart);

            await Assert.ThrowsExactlyAsync<SlotUnavailableException>(() => MoveAsync(id, NewStart));

            Assert.AreEqual((OldStart, OldStart.AddHours(1)), await TimesAsync(id));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_1")]
        public async Task SaveReschedule_ToSlotOfACancelledAppointment_IsAllowed()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);
            var cancelled = await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, NewStart);
            await TestDatabase.ExecuteAsync("UPDATE Appointments SET Status = @s WHERE Id = @id",
                new SqlParameter("@s", nameof(AppointmentStatus.Geannuleerd)), new SqlParameter("@id", cancelled));

            await MoveAsync(id, NewStart);

            Assert.AreEqual(NewStart, (await TimesAsync(id)).Start);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_3")]
        public async Task GetBusyIntervalsExcept_LeavesOutOnlyTheAppointmentWithThatId()
        {
            var moving = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, NewStart);
            var deVriesId = await AfsAppointmentsQueries.SpecialistIdAsync(DeVries);

            var busy = await new PlanningRepository(DbContext).GetBusyIntervalsExceptAsync(
                deVriesId, moving, OldStart.Date, NewStart.Date.AddDays(1));

            CollectionAssert.AreEqual(new[] { (NewStart, NewStart.AddHours(1)) }, busy.ToArray(),
                "Alleen de afspraak die verzet wordt, telt niet als bezet; andere afspraken wel.");
        }
    }
}
