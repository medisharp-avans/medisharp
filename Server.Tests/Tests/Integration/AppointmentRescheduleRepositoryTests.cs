using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models.Enums;
using Moq;
using Server.Repositories;
using Server.Repositories.InterFaces;
using Server.Services;
using Server.Services.InterFaces;
using Server.Tests.Utils;
using Server.Utils;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Services.InterFaces.Claims;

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
            // Stored as UTC, the tests think in Dutch time.
            return (ConvertDateTimeTo.DutchTime((DateTime)row["StartTime"]), ConvertDateTimeTo.DutchTime((DateTime)row["EndTime"]));
        }

        private async Task MoveAsync(int id, DateTime newStart)
        {
            var appointment = await _sut.GetForChangeAsync(id);
            var duration = appointment!.EndTime - appointment.StartTime;
            appointment.StartTime = ConvertDateTimeTo.UtcTime(newStart);
            appointment.EndTime = appointment.StartTime + duration;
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
        [TestCategory("TC-AFS-04b_2_1")]
        public async Task Reschedule_TwoOverlappingSlotsAtTheSameMoment_OnlyOneSucceeds()
        {
            // Twee medewerkers verzetten tegelijk twee afspraken van Dr. De Vries naar 10:00 en 10:30 (overlappend, andere starttijd).
            // Beide controles gebeuren voordat iemand opslaat; de unieke index vangt dit niet af.
            var jan = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, OldStart);
            var piet = await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, OldStart.AddDays(1));
            var target = new DateTime(2027, 1, 19, 10, 0, 0);

            using var bothChecked = new CountdownEvent(2);
            var results = await Task.WhenAll(
                Task.Run(() => TryRescheduleAsync(jan, target, bothChecked)),
                Task.Run(() => TryRescheduleAsync(piet, target.AddMinutes(30), bothChecked)));

            Assert.AreEqual(1, results.Count(r => r == "verzet"), string.Join(", ", results));
            Assert.AreEqual(1, results.Count(r => r == "bezet"), string.Join(", ", results));
            var moved = await TestDatabase.QueryAsync(
                "SELECT COUNT(*) FROM Appointments WHERE StartTime < @end AND EndTime > @start",
                new SqlParameter("@start", ConvertDateTimeTo.UtcTime(target)), new SqlParameter("@end", ConvertDateTimeTo.UtcTime(target.AddMinutes(90))));
            Assert.AreEqual(1, Convert.ToInt32(moved.Rows[0][0]), "Er mogen geen twee overlappende afspraken zijn.");
        }

        /// <summary>
        /// Reschedules one appointment with its own DbContext, like one HTTP request. After checking the busy times,
        /// it waits until the other request has checked too, so both checks happen before either one saves.
        /// </summary>
        private static async Task<string> TryRescheduleAsync(int appointmentId, DateTime newStart, CountdownEvent bothChecked)
        {
            await using var context = TestDatabase.CreateDbContext();
            var planning = new PlanningRepository(context);
            var planningMock = new Mock<IPlanningRepository>();
            planningMock
                .Setup(r => r.GetBusyIntervalsExceptAsync(It.IsAny<int>(), It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()))
                .Returns<int, int, DateTime, DateTime>(async (specialist, excluded, from, to) =>
                {
                    var busy = await planning.GetBusyIntervalsExceptAsync(specialist, excluded, from, to);
                    bothChecked.Signal();
                    bothChecked.Wait(TimeSpan.FromSeconds(3));
                    return busy;
                });

            var service = new AppointmentService(
                new AppointmentRepository(context),
                new Mock<IPlanningService>().Object,
                planningMock.Object,
                new Mock<ICalculateService>().Object,
                new Mock<IClaimService>().Object,
                new Mock<IAppointmentNotificationService>().Object,
                FixedTimeProvider.AtDutchTime(new DateTime(2027, 1, 11, 12, 0, 0)));

            try
            {
                await service.RescheduleAppointmentAsync(appointmentId, 0, UserRole.Ziekenhuismedewerker, newStart);
                return "verzet";
            }
            catch (SlotUnavailableException)
            {
                return "bezet";
            }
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
