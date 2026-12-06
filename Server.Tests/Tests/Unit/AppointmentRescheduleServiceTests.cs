using Moq;
using Server.Exceptions;
using Server.Models;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services;
using Server.Services.InterFaces;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Unit
{
    /// <summary>
    /// Unit tests for rescheduling appointments (AFS-04b).
    /// The clock is fixed on Monday 11 January 2027 12:00 (Dutch time). The appointment is on
    /// Tuesday 12 January 10:00–11:00 with specialist 2; working hours are Monday to Friday 09:00–17:00.
    /// </summary>
    [TestClass]
    public class AppointmentRescheduleServiceTests : TestBase
    {
        private static readonly DateTime Now = new(2027, 1, 11, 12, 0, 0);
        private static readonly DateTime CurrentStart = new(2027, 1, 12, 10, 0, 0);
        private static readonly DateTime NewStart = new(2027, 1, 19, 11, 0, 0);

        private const int SpecialistUserId = 20;
        private const int SpecialistId = 2;
        private const int OtherSpecialistUserId = 30;
        private const int EmployeeUserId = 40;
        private const int PatientUserId = 10;

        private Mock<IAppointmentRepository> _repositoryMock = null!;
        private Mock<IPlanningRepository> _planningRepositoryMock = null!;
        private AppointmentService _sut = null!;
        private Appointment _appointment = null!;
        private List<(DateTime Start, DateTime End)> _busy = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IAppointmentRepository>();
            _planningRepositoryMock = new Mock<IPlanningRepository>();

            _sut = new AppointmentService(
                _repositoryMock.Object,
                new Mock<IPlanningService>().Object,
                _planningRepositoryMock.Object,
                new Mock<ICalculateService>().Object,
                FixedTimeProvider.AtDutchTime(Now));

            _appointment = new Appointment
            {
                Id = 7,
                PatientId = 1,
                SpecialistId = SpecialistId,
                StartTime = CurrentStart,
                EndTime = CurrentStart.AddHours(1),
                Status = AppointmentStatus.Ingepland
            };
            _repositoryMock.Setup(r => r.GetForChangeAsync(7)).ReturnsAsync(() => _appointment);

            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(SpecialistUserId))
                .ReturnsAsync(new Specialist { Id = SpecialistId, UserId = SpecialistUserId });
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(OtherSpecialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = OtherSpecialistUserId });

            // The appointment itself is always one of the busy intervals of its specialist.
            _busy = [(CurrentStart, CurrentStart.AddHours(1))];
            _planningRepositoryMock
                .Setup(r => r.GetBusyIntervalsAsync(SpecialistId, It.IsAny<DateTime>(), It.IsAny<DateTime>()))
                .ReturnsAsync(() => _busy.ToList());

            _repositoryMock.Setup(r => r.SaveRescheduleAsync(It.IsAny<Appointment>())).Returns(Task.CompletedTask);
        }

        private void VerifyNotSaved() =>
            _repositoryMock.Verify(r => r.SaveRescheduleAsync(It.IsAny<Appointment>()), Times.Never);

        #region AC-AFS-04b_1 – Afspraak verzetten

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_1")]
        public async Task Reschedule_AsEmployee_ToFreeSlot_MovesAppointmentAndKeepsDuration()
        {
            var result = await _sut.RescheduleAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, NewStart);

            Assert.AreEqual(NewStart, result.StartTime);
            Assert.AreEqual(NewStart.AddHours(1), result.EndTime);
            Assert.AreEqual(NewStart, _appointment.StartTime);
            Assert.AreEqual(NewStart.AddHours(1), _appointment.EndTime);
            Assert.AreEqual(AppointmentStatus.Ingepland, _appointment.Status);
            _repositoryMock.Verify(r => r.SaveRescheduleAsync(_appointment), Times.Once);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_2")]
        public async Task Reschedule_AsSpecialist_OwnAppointment_IsAllowed()
        {
            var result = await _sut.RescheduleAppointmentAsync(7, SpecialistUserId, UserRole.Specialist, NewStart);

            Assert.AreEqual(NewStart, result.StartTime);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_1")]
        public async Task Reschedule_OverlappingOnlyItsOwnCurrentTime_IsAllowed()
        {
            // Een half uur later op dezelfde dag overlapt alleen met de afspraak zelf.
            var later = CurrentStart.AddMinutes(30);

            var result = await _sut.RescheduleAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, later);

            Assert.AreEqual(later, result.StartTime);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_5")]
        [DataRow(UserRole.Patient, PatientUserId)]
        [DataRow(UserRole.Huisarts, 50)]
        [DataRow(UserRole.Systeembeheerder, 60)]
        public async Task Reschedule_RoleWithoutPermission_IsForbidden(UserRole role, int userId)
        {
            await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
                _sut.RescheduleAppointmentAsync(7, userId, role, NewStart));

            VerifyNotSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_5")]
        public async Task Reschedule_AsSpecialist_AppointmentOfOtherSpecialist_IsForbidden()
        {
            await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
                _sut.RescheduleAppointmentAsync(7, OtherSpecialistUserId, UserRole.Specialist, NewStart));

            VerifyNotSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_4")]
        [DataRow(AppointmentStatus.Geannuleerd)]
        [DataRow(AppointmentStatus.TeLaatGeannuleerd)]
        [DataRow(AppointmentStatus.Voltooid)]
        public async Task Reschedule_AppointmentThatIsNotPlanned_IsRefused(AppointmentStatus status)
        {
            _appointment.Status = status;

            await Assert.ThrowsExactlyAsync<AppointmentNotChangeableException>(() =>
                _sut.RescheduleAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, NewStart));

            VerifyNotSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_4")]
        public async Task Reschedule_AppointmentInThePast_IsRefused()
        {
            _appointment.StartTime = Now.AddDays(-1);
            _appointment.EndTime = Now.AddDays(-1).AddHours(1);

            await Assert.ThrowsExactlyAsync<AppointmentNotChangeableException>(() =>
                _sut.RescheduleAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, NewStart));
        }

        [TestMethod]
        public async Task Reschedule_UnknownAppointment_ThrowsKeyNotFound()
        {
            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                _sut.RescheduleAppointmentAsync(404, EmployeeUserId, UserRole.Ziekenhuismedewerker, NewStart));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_3")]
        [DataRow("2027-01-11T11:00:00", DisplayName = "In het verleden")]
        [DataRow("2027-01-12T10:00:00", DisplayName = "Hetzelfde tijdstip")]
        [DataRow("2027-01-16T10:00:00", DisplayName = "Zaterdag")]
        [DataRow("2027-01-19T08:45:00", DisplayName = "Voor 09:00")]
        [DataRow("2027-01-19T16:15:00", DisplayName = "Eindigt na 17:00")]
        [DataRow("2027-01-19T10:10:00", DisplayName = "Niet op een kwartier")]
        public async Task Reschedule_ToTimeOutsideTheBookableSlots_IsRejected(string newStart)
        {
            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                _sut.RescheduleAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, DateTime.Parse(newStart)));

            VerifyNotSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_3")]
        public async Task Reschedule_EndingExactlyAtFive_IsAllowed()
        {
            var lastSlot = new DateTime(2027, 1, 19, 16, 0, 0);

            var result = await _sut.RescheduleAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, lastSlot);

            Assert.AreEqual(new DateTime(2027, 1, 19, 17, 0, 0), result.EndTime);
        }

        #endregion

        #region AC-AFS-04b_2 – Nieuw tijdslot is net bezet

        [TestMethod]
        [TestCategory("TC-AFS-04b_2_1")]
        public async Task Reschedule_ToSlotThatIsTakenMeanwhile_KeepsOriginalAppointment()
        {
            _busy.Add((NewStart, NewStart.AddHours(1)));

            var exception = await Assert.ThrowsExactlyAsync<SlotUnavailableException>(() =>
                _sut.RescheduleAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, NewStart));

            Assert.AreEqual("Dit tijdslot is niet meer beschikbaar.", exception.Message);
            Assert.AreEqual(CurrentStart, _appointment.StartTime, "De oorspronkelijke afspraak moet ongewijzigd blijven.");
            VerifyNotSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_2_2")]
        public async Task Reschedule_ToSlotThatOverlapsPartly_IsRefused()
        {
            // Een privéafspraak van 11:30 tot 12:00 overlapt met 11:00–12:00.
            _busy.Add((NewStart.AddMinutes(30), NewStart.AddHours(1)));

            await Assert.ThrowsExactlyAsync<SlotUnavailableException>(() =>
                _sut.RescheduleAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, NewStart));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_2_1")]
        public async Task Reschedule_RaceLostWhileSaving_KeepsOriginalTimesOnTheEntity()
        {
            _repositoryMock.Setup(r => r.SaveRescheduleAsync(It.IsAny<Appointment>()))
                .ThrowsAsync(new SlotUnavailableException("Dit tijdslot is niet meer beschikbaar."));

            await Assert.ThrowsExactlyAsync<SlotUnavailableException>(() =>
                _sut.RescheduleAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, NewStart));

            Assert.AreEqual(CurrentStart, _appointment.StartTime);
            Assert.AreEqual(CurrentStart.AddHours(1), _appointment.EndTime);
        }

        #endregion

        #region Beschikbare tijdsloten

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_3")]
        public async Task GetAvailableSlots_OnlyFutureWorkingHourSlotsWithTheSameDuration()
        {
            var slots = await _sut.GetAvailableSlotsAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, null, 7);

            Assert.IsNotEmpty(slots);
            Assert.IsTrue(slots.All(s => s.StartTime > Now), "Geen tijdsloten in het verleden.");
            Assert.IsTrue(slots.All(s => s.EndTime - s.StartTime == TimeSpan.FromHours(1)), "De duur blijft gelijk.");
            Assert.IsTrue(slots.All(s => s.StartTime.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)));
            Assert.IsTrue(slots.All(s => s.StartTime.TimeOfDay >= TimeSpan.FromHours(9) && s.EndTime.TimeOfDay <= TimeSpan.FromHours(17)));
            Assert.IsTrue(slots.All(s => s.StartTime.Minute % 15 == 0));
            // Vandaag na 12:00 is de eerste vrije starttijd 12:15 (12:00 is "nu").
            Assert.AreEqual(new DateTime(2027, 1, 11, 12, 15, 0), slots[0].StartTime);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_3")]
        public async Task GetAvailableSlots_LeavesOutTheCurrentTimeAndBusyTimes()
        {
            _busy.Add((NewStart, NewStart.AddHours(1)));

            var slots = await _sut.GetAvailableSlotsAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, null, 14);

            Assert.IsFalse(slots.Any(s => s.StartTime == CurrentStart), "Het huidige tijdstip is geen nieuw tijdslot.");
            Assert.IsFalse(slots.Any(s => s.StartTime < NewStart.AddHours(1) && s.EndTime > NewStart), "Bezette tijd wordt aangeboden.");
            Assert.IsTrue(slots.Any(s => s.StartTime == CurrentStart.AddMinutes(30)), "Overlap met de afspraak zelf is geen probleem.");
        }

        [TestMethod]
        public async Task GetAvailableSlots_AsksOnlyForTheBusyTimesOfTheSameSpecialist()
        {
            await _sut.GetAvailableSlotsAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, null, 7);

            _planningRepositoryMock.Verify(r => r.GetBusyIntervalsAsync(It.Is<int>(id => id != SpecialistId), It.IsAny<DateTime>(), It.IsAny<DateTime>()), Times.Never);
        }

        [TestMethod]
        [DataRow(0)]
        [DataRow(61)]
        public async Task GetAvailableSlots_InvalidNumberOfDays_IsRejected(int days)
        {
            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                _sut.GetAvailableSlotsAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, null, days));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_5")]
        public async Task GetAvailableSlots_AsPatient_IsForbidden()
        {
            await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
                _sut.GetAvailableSlotsAsync(7, PatientUserId, UserRole.Patient, null, 7));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04b_1_4")]
        public async Task GetAvailableSlots_CancelledAppointment_IsRefused()
        {
            _appointment.Status = AppointmentStatus.Geannuleerd;

            await Assert.ThrowsExactlyAsync<AppointmentNotChangeableException>(() =>
                _sut.GetAvailableSlotsAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, null, 7));
        }

        [TestMethod]
        public async Task GetAvailableSlots_FromDateInThePast_StartsToday()
        {
            var slots = await _sut.GetAvailableSlotsAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, new DateOnly(2026, 12, 1), 2);

            Assert.IsTrue(slots.All(s => s.StartTime > Now));
        }

        #endregion
    }
}
