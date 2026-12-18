
using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Repositories;
using Server.Tests.TestDb.DataInitializers;
using Server.Utils;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Integration tests for HasOverlapAsync and GetBusyIntervalsAsync of PlanningRepository.
    /// Uses the seed: specialist 1 (KNO), specialist 2 (KNO), patient 2 and general practitioner 1.
    /// </summary>
    [TestClass]
    public class PlanningRepositoryAvailabilityTests : DatabaseTestBase
    {
        private static readonly DateTime Start = new(2027, 1, 12, 10, 0, 0);
        private static readonly DateTime End = new(2027, 1, 12, 11, 0, 0);

        private AppointmentRepository _appointments = null!;
        private PlanningRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestInitialize]
        public async Task CreateSut()
        {
            _appointments = new AppointmentRepository(DbContext);
            _sut = new PlanningRepository(DbContext);
            await Task.CompletedTask;
        }

        /// <summary>
        /// Creates an appointment for specialist 1 from 10:00 to 11:00.
        /// </summary>
        private async Task<Appointment> ArrangeAppointmentAsync() =>
            await _appointments.CreateWithReferralAsync(
                new CreateAppointmentDTO
                {
                    PatientId = 2,
                    SpecialistId = 1,
                    StartTime = ConvertDateTimeTo.UtcTime(Start),
                    EndTime = ConvertDateTimeTo.UtcTime(End)
                },
                new CreateReferralRequestDTO
                {
                    PatientId = 2,
                    GeneralPractitionerId = 1,
                    Specialism = Specialism.KNO,
                    Reason = "Oorpijn",
                    Urgency = ReferralUrgency.Regulier,
                    TreatmentCode = "KNO002"
                });

        #region HasOverlapAsync

        [TestMethod]
        public async Task HasOverlapAsync_ExistingAppointment_DetectsOverlapButNotAdjacentSlots()
        {
            await ArrangeAppointmentAsync();

            Assert.IsTrue(
                await _sut.HasOverlapAsync(1, Start, End),
                "Hetzelfde tijdslot moet overlap geven.");

            Assert.IsTrue(
                await _sut.HasOverlapAsync(1, Start.AddMinutes(30), End.AddMinutes(30)),
                "Een gedeeltelijk overlappend tijdslot moet overlap geven.");

            Assert.IsFalse(
                await _sut.HasOverlapAsync(1, End, End.AddHours(1)),
                "Een tijdslot direct na de afspraak mag geen overlap geven.");

            Assert.IsFalse(
                await _sut.HasOverlapAsync(1, Start.AddHours(-1), Start),
                "Een tijdslot direct voor de afspraak mag geen overlap geven.");

            Assert.IsFalse(
                await _sut.HasOverlapAsync(2, Start, End),
                "Een afspraak van een andere specialist mag geen overlap geven.");
        }

        [TestMethod]
        public async Task HasOverlapAsync_NoAppointments_ReturnsFalse()
        {
            var result = await _sut.HasOverlapAsync(1, Start, End);

            Assert.IsFalse(result);
        }

        [TestMethod]
        public async Task HasOverlapAsync_CancelledAppointment_ReturnsFalse()
        {
            await ArrangeAppointmentAsync();

            var appointment = await DbContext.Appointments
                .FirstAsync(a => a.SpecialistId == 1);

            appointment.Status = AppointmentStatus.Geannuleerd;
            await DbContext.SaveChangesAsync();

            var result = await _sut.HasOverlapAsync(1, Start, End);

            Assert.IsFalse(result);
        }

        #endregion

        #region GetBusyIntervalsAsync

        [TestMethod]
        public async Task GetBusyIntervalsAsync_CombinesAppointmentsAndExternalEventsInLocalTime()
        {
            // Arrange: internal appointment from 10:00 to 11:00 local time.
            await ArrangeAppointmentAsync();

            // External event on January 12, 2027.
            // Winter time (CET): 13:00 - 14:30 UTC becomes 14:00 - 15:30 local time.
            DbContext.ExternalCalendarEvents.Add(new ExternalCalendarEvent
            {
                SpecialistId = 1,
                ExternalUid = "ical-event-1",
                Title = "Privé afspraak",
                StartUtc = new DateTime(2027, 1, 12, 13, 0, 0, DateTimeKind.Utc),
                EndUtc = new DateTime(2027, 1, 12, 14, 30, 0, DateTimeKind.Utc),
                IsAllDay = false
            });

            await DbContext.SaveChangesAsync();

            var windowStart = new DateTime(2027, 1, 12, 0, 0, 0);
            var windowEnd = new DateTime(2027, 1, 19, 0, 0, 0);

            // Act
            var intervals = await _sut.GetBusyIntervalsAsync(
                1,
                windowStart,
                windowEnd);

            // Assert
            Assert.AreEqual(2, intervals.Count);

            Assert.IsTrue(
                intervals.Any(i => i.Start == Start && i.End == End),
                "De interne afspraak ontbreekt.");

            Assert.IsTrue(
                intervals.Any(i =>
                    i.Start == new DateTime(2027, 1, 12, 14, 0, 0) &&
                    i.End == new DateTime(2027, 1, 12, 15, 30, 0)),
                "Het externe agenda-item is niet correct omgerekend naar Nederlandse tijd.");
        }

        [TestMethod]
        public async Task GetBusyIntervalsAsync_IgnoresCancelledAppointmentsAndOtherSpecialists()
        {
            // Arrange: cancelled appointment for specialist 1.
            await ArrangeAppointmentAsync();

            var cancelled = await DbContext.Appointments
                .FirstAsync(a => a.SpecialistId == 1);

            cancelled.Status = AppointmentStatus.Geannuleerd;

            // External event for specialist 2.
            DbContext.ExternalCalendarEvents.Add(new ExternalCalendarEvent
            {
                SpecialistId = 2,
                ExternalUid = "ical-other-specialist",
                Title = "Andere arts",
                StartUtc = new DateTime(2027, 1, 12, 10, 0, 0, DateTimeKind.Utc),
                EndUtc = new DateTime(2027, 1, 12, 11, 0, 0, DateTimeKind.Utc)
            });

            await DbContext.SaveChangesAsync();

            var windowStart = new DateTime(2027, 1, 12, 0, 0, 0);
            var windowEnd = new DateTime(2027, 1, 19, 0, 0, 0);

            // Act
            var intervals = await _sut.GetBusyIntervalsAsync(
                1,
                windowStart,
                windowEnd);

            // Assert
            Assert.AreEqual(0, intervals.Count);
        }

        [TestMethod]
        public async Task GetBusyIntervalsAsync_OutsideSearchWindow_ReturnsEmptyList()
        {
            // Arrange
            await ArrangeAppointmentAsync();

            var windowStart = new DateTime(2027, 2, 1, 0, 0, 0);
            var windowEnd = new DateTime(2027, 2, 22, 0, 0, 0);

            // Act
            var result = await _sut.GetBusyIntervalsAsync(
                1,
                windowStart,
                windowEnd);

            // Assert
            Assert.AreEqual(0, result.Count);
        }

        #endregion
    }
}
