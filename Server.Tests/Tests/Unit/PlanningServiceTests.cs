
using Moq;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services;
using Server.Services.InterFaces;

namespace Server.Tests.Tests.Unit
{
    /// <summary>
    /// Unit tests for the 3-week automatic scheduling algorithm in PlanningService:
    /// validates workday/working-hour boundaries, 15-minute slot stepping, end-time overlap checks,
    /// preferred specialist priority, and fallback to other specialists in the same specialism.
    /// </summary>
    [TestClass]
    public class PlanningServiceTests
    {
        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        private Mock<IPlanningRepository> _repositoryMock = null!;
        private Mock<ICalculateService> _calculateServiceMock = null!;
        private Mock<IAuditService> _auditServiceMock = null!;
        private PlanningService _sut = null!;

        private DateTime _windowStart;
        private DateTime _windowEnd;
        private DateTime _firstWorkdayAtNine;

        [TestInitialize]
        public void Setup()
        {
            var dutchNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone);
            _windowStart = dutchNow.Date.AddDays(1);
            _windowEnd = _windowStart.AddDays(21);

            // Find the first Monday-Friday day inside the 21-day window so tests pass regardless of the day they run.
            var firstWorkday = _windowStart;
            while (firstWorkday.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                firstWorkday = firstWorkday.AddDays(1);
            }

            _firstWorkdayAtNine = firstWorkday.AddHours(9);

            _repositoryMock = new Mock<IPlanningRepository>();
            _calculateServiceMock = new Mock<ICalculateService>();
            _auditServiceMock = new Mock<IAuditService>();

            _sut = new PlanningService(
                _repositoryMock.Object,
                _calculateServiceMock.Object,
                Mock.Of<IAgendaService>(),
                _auditServiceMock.Object);

            // Default treatment duration: 1 hour (4 quarters).
            _calculateServiceMock
                .Setup(c => c.CalculateAppointmentEndTime(It.IsAny<DateTime>(), "KNO002"))
                .ReturnsAsync((DateTime start, string _) => start.AddHours(1));

            // Default: no other specialists unless configured in the test.
            SetupSpecialistsOfSpecialism();
        }

        private static AppointmentAutomaticRequestDTO Dto(int? preferredSpecialistId = null) => new()
        {
            PatientId = 1,
            Specialism = Specialism.KNO,
            PreferredSpecialistId = preferredSpecialistId,
            Reason = "Oorpijn",
            Urgency = ReferralUrgency.Regulier,
            TreatmentCode = "KNO002"
        };

        private void SetupBusyIntervals(
            int specialistId,
            params (DateTime Start, DateTime End)[] intervals) =>
            _repositoryMock
                .Setup(r => r.GetBusyIntervalsAsync(specialistId, _windowStart, _windowEnd))
                .ReturnsAsync(intervals.ToList());

        private void SetupSpecialistsOfSpecialism(params int?[] ids) =>
            _repositoryMock
                .Setup(r => r.GetSpecialistsBySpecialism("KNO"))
                .ReturnsAsync([.. ids.Select(id => new PlanningResponseDTO { SpecialistId = id })]);

        private static DateTime NextWorkday(DateTime date)
        {
            var next = date.Date.AddDays(1);

            while (next.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                next = next.AddDays(1);
            }

            return next;
        }

        #region Repository forwarding tests

        [TestMethod]
        public async Task GetPatientsAsync_ReturnsPatientsFromRepository()
        {
            var patients = new List<PlanningResponseDTO>
            {
                new() { patientId = 1, patientFullName = "Jan Jansen" }
            };

            _repositoryMock
                .Setup(r => r.GetAllPatientsAsync())
                .ReturnsAsync(patients);

            var result = await _sut.GetPatientsAsync();

            Assert.AreSame(patients, result);

            _repositoryMock.Verify(
                r => r.GetAllPatientsAsync(),
                Times.Once);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_1")]
        public async Task GetPatientsAsync_LogsViewOfPatientListInAuditTrail()
        {
            _repositoryMock
                .Setup(r => r.GetAllPatientsAsync())
                .ReturnsAsync([new() { patientId = 1, patientFullName = "Jan Jansen" }]);

            await _sut.GetPatientsAsync();

            _auditServiceMock.Verify(
                a => a.LogViewAsync(nameof(Patient), null, null, It.Is<string>(d => d.Contains("1 patiënten"))),
                Times.Once);
        }

        [TestMethod]
        public async Task GetCodesBySpecialist_ReturnsCodesFromRepository()
        {
            var codes = new List<TreatmentCode>();

            _repositoryMock
                .Setup(r => r.GetCodesBySpecialism("KNO"))
                .ReturnsAsync(codes);

            var result = await _sut.GetCodesBySpecialist("KNO");

            Assert.AreSame(codes, result);

            _repositoryMock.Verify(
                r => r.GetCodesBySpecialism("KNO"),
                Times.Once);
        }

        [TestMethod]
        public async Task GetSpecialistsBySpecialism_ReturnsSpecialistsFromRepository()
        {
            var specialists = new List<PlanningResponseDTO>
            {
                new()
                {
                    SpecialistId = 2,
                    SpecialistFullName = "Dr. De Vries"
                }
            };

            _repositoryMock
                .Setup(r => r.GetSpecialistsBySpecialism("KNO"))
                .ReturnsAsync(specialists);

            var result = await _sut.GetSpecialistsBySpecialism("KNO");

            Assert.AreSame(specialists, result);

            _repositoryMock.Verify(
                r => r.GetSpecialistsBySpecialism("KNO"),
                Times.Once);
        }

        [TestMethod]
        public async Task GetSpecialismByUserId_ExistingUser_ReturnsSpecialist()
        {
            var specialist = new Specialist
            {
                Id = 2,
                UserId = 10
            };

            _repositoryMock
                .Setup(r => r.GetSpecialistAsync(10))
                .ReturnsAsync(specialist);

            var result = await _sut.GetSpecialismByUserId(10);

            Assert.AreSame(specialist, result);

            _repositoryMock.Verify(
                r => r.GetSpecialistAsync(10),
                Times.Once);
        }

        [TestMethod]
        public async Task GetSpecialismByUserId_UnknownUser_ReturnsNull()
        {
            _repositoryMock
                .Setup(r => r.GetSpecialistAsync(99))
                .ReturnsAsync((Specialist?)null);

            var result = await _sut.GetSpecialismByUserId(99);

            Assert.IsNull(result);
        }

        #endregion

        #region Automatic appointment scheduling tests

        [TestMethod]
        public async Task SetSpecialistForAppointment_PreferredSpecialistCompletelyFree_SchedulesFirstWorkdayAtNine()
        {
            SetupBusyIntervals(2);

            var result = await _sut.SetSpecialistForAppointment(
                Dto(preferredSpecialistId: 2));

            Assert.AreEqual(2, result.SpecialistId);
            Assert.AreEqual(_firstWorkdayAtNine, result.StartTime);
            Assert.AreEqual(_firstWorkdayAtNine.AddHours(1), result.EndTime);

            // Preferred specialist had a slot, so no busy intervals needed to be fetched for other specialists.
            _repositoryMock.Verify(
                r => r.GetBusyIntervalsAsync(2, _windowStart, _windowEnd),
                Times.Once);

            _repositoryMock.Verify(
                r => r.GetBusyIntervalsAsync(
                    It.Is<int>(id => id != 2),
                    It.IsAny<DateTime>(),
                    It.IsAny<DateTime>()),
                Times.Never);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_ValidDto_CalculatesDurationFromTreatmentCode()
        {
            SetupBusyIntervals(2);

            await _sut.SetSpecialistForAppointment(
                Dto(preferredSpecialistId: 2));

            _calculateServiceMock.Verify(
                c => c.CalculateAppointmentEndTime(
                    It.IsAny<DateTime>(),
                    "KNO002"),
                Times.Once);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_EndTimeSpillsOverIntoLaterEvent_SkipsToSlotAfterEvent()
        {
            // 09:00 - 09:30 looks free, but a 1-hour appointment (09:00 - 10:00) would overlap with 09:30 - 10:15.
            // The algorithm must skip 09:00, 09:15, 09:30, 09:45, 10:00 and schedule at 10:15 - 11:15.
            SetupBusyIntervals(
                2,
                (_firstWorkdayAtNine.AddMinutes(30), _firstWorkdayAtNine.AddMinutes(75)));

            var result = await _sut.SetSpecialistForAppointment(
                Dto(preferredSpecialistId: 2));

            Assert.AreEqual(2, result.SpecialistId);
            Assert.AreEqual(_firstWorkdayAtNine.AddMinutes(75), result.StartTime);
            Assert.AreEqual(_firstWorkdayAtNine.AddMinutes(135), result.EndTime);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_RemainingDayTooShortBeforeFivePm_MovesToNextWorkdayAtNine()
        {
            // Busy from 09:00 until 16:15 -> only 45 minutes left before 17:00, not enough for a 1-hour treatment.
            SetupBusyIntervals(
                2,
                (_firstWorkdayAtNine, _firstWorkdayAtNine.Date.AddHours(16).AddMinutes(15)));

            var result = await _sut.SetSpecialistForAppointment(
                Dto(preferredSpecialistId: 2));

            var expectedNextWorkday = NextWorkday(_firstWorkdayAtNine).AddHours(9);

            Assert.AreEqual(expectedNextWorkday, result.StartTime);
            Assert.AreEqual(expectedNextWorkday.AddHours(1), result.EndTime);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_AppointmentEndsExactlyAtFivePm_IsScheduled()
        {
            SetupBusyIntervals(2);

            // Make the appointment duration exactly 8 hours.
            _calculateServiceMock
                .Setup(c => c.CalculateAppointmentEndTime(
                    It.IsAny<DateTime>(),
                    "KNO002"))
                .ReturnsAsync((DateTime start, string _) => start.AddHours(8));

            var result = await _sut.SetSpecialistForAppointment(
                Dto(preferredSpecialistId: 2));

            Assert.AreEqual(_firstWorkdayAtNine, result.StartTime);
            Assert.AreEqual(_firstWorkdayAtNine.Date.AddHours(17), result.EndTime);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_ExistingAppointmentEndsAtCandidateStart_SchedulesImmediatelyAfter()
        {
            // Existing appointment ends at 10:00.
            SetupBusyIntervals(
                2,
                (_firstWorkdayAtNine, _firstWorkdayAtNine.AddHours(1)));

            var result = await _sut.SetSpecialistForAppointment(
                Dto(preferredSpecialistId: 2));

            // The new appointment can start immediately at 10:00.
            Assert.AreEqual(_firstWorkdayAtNine.AddHours(1), result.StartTime);
            Assert.AreEqual(_firstWorkdayAtNine.AddHours(2), result.EndTime);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_PreferredSpecialistHasLaterSlot_IsChosenBeforeOtherSpecialists()
        {
            SetupSpecialistsOfSpecialism(2, 3);

            // Specialist 2 is only available from 10:00.
            SetupBusyIntervals(
                2,
                (_firstWorkdayAtNine, _firstWorkdayAtNine.AddHours(1)));

            // Specialist 3 is available from 09:00.
            SetupBusyIntervals(3);

            var result = await _sut.SetSpecialistForAppointment(
                Dto(preferredSpecialistId: 2));

            Assert.AreEqual(2, result.SpecialistId);
            Assert.AreEqual(_firstWorkdayAtNine.AddHours(1), result.StartTime);

            // Specialist 3 does not need to be checked.
            _repositoryMock.Verify(
                r => r.GetBusyIntervalsAsync(3, _windowStart, _windowEnd),
                Times.Never);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_PreferredSpecialistFullForThreeWeeks_FallsBackToAvailableSpecialist()
        {
            // Preferred specialist 2 is completely blocked for the entire 21-day window.
            SetupBusyIntervals(2, (_windowStart, _windowEnd));
            SetupSpecialistsOfSpecialism(2, 3, 4);
            SetupBusyIntervals(3, (_windowStart, _windowEnd));
            SetupBusyIntervals(4);

            var result = await _sut.SetSpecialistForAppointment(
                Dto(preferredSpecialistId: 2));

            Assert.AreEqual(4, result.SpecialistId);
            Assert.AreEqual(_firstWorkdayAtNine, result.StartTime);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_NoPreference_ReturnsFirstAvailableSpecialistOfSpecialism()
        {
            SetupSpecialistsOfSpecialism(3, 4);
            SetupBusyIntervals(3);
            SetupBusyIntervals(4);

            var result = await _sut.SetSpecialistForAppointment(Dto());

            Assert.AreEqual(3, result.SpecialistId);
            Assert.AreEqual(_firstWorkdayAtNine, result.StartTime);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_SpecialistWithoutId_IsSkipped()
        {
            SetupSpecialistsOfSpecialism(null, 4);
            SetupBusyIntervals(4);

            var result = await _sut.SetSpecialistForAppointment(Dto());

            Assert.AreEqual(4, result.SpecialistId);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_NobodyAvailableInThreeWeeks_ThrowsSlotUnavailable()
        {
            SetupBusyIntervals(2, (_windowStart, _windowEnd));
            SetupSpecialistsOfSpecialism(3, 4);
            SetupBusyIntervals(3, (_windowStart, _windowEnd));
            SetupBusyIntervals(4, (_windowStart, _windowEnd));

            var exception = await Assert.ThrowsAsync<SlotUnavailableException>(
                () => _sut.SetSpecialistForAppointment(
                    Dto(preferredSpecialistId: 2)));

            Assert.Contains(
                "Geen beschikbare specialist gevonden",
                exception.Message);
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_NoSpecialistsInSpecialism_ThrowsSlotUnavailable()
        {
            SetupSpecialistsOfSpecialism();

            await Assert.ThrowsAsync<SlotUnavailableException>(
                () => _sut.SetSpecialistForAppointment(Dto()));
        }

        [TestMethod]
        public async Task SetSpecialistForAppointment_UnknownTreatmentCode_ThrowsAndChecksNothing()
        {
            _calculateServiceMock
                .Setup(c => c.CalculateAppointmentEndTime(
                    It.IsAny<DateTime>(),
                    "ONBEKEND"))
                .ThrowsAsync(new KeyNotFoundException(
                    "Zorgcode ONBEKEND bestaat niet."));

            var dto = Dto(preferredSpecialistId: 2);
            dto.TreatmentCode = "ONBEKEND";

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.SetSpecialistForAppointment(dto));

            _repositoryMock.VerifyNoOtherCalls();
        }

        #endregion

        #region DescribeInvalidAppointmentTime

        // Planning period: Monday 11 January 2027 up to (not including) Monday 1 February 2027.
        private static readonly DateTime WindowStart = new(2027, 1, 11);
        private static readonly DateTime WindowEnd = new(2027, 2, 1);

        private static string? Describe(DateTime start, int minutes = 60) =>
            PlanningService.DescribeInvalidAppointmentTime(start, start.AddMinutes(minutes), WindowStart, WindowEnd);

        [TestMethod]
        public void DescribeInvalidAppointmentTime_ValidTime_ReturnsNull()
        {
            Assert.IsNull(Describe(new DateTime(2027, 1, 12, 10, 0, 0)));
        }

        [TestMethod]
        public void DescribeInvalidAppointmentTime_BeforePlanningPeriod_SaysFromTomorrow()
        {
            StringAssert.Contains(Describe(new DateTime(2027, 1, 10, 10, 0, 0)), "vanaf morgen");
        }

        [TestMethod]
        public void DescribeInvalidAppointmentTime_AfterPlanningPeriod_NamesLastDay()
        {
            StringAssert.Contains(Describe(new DateTime(2027, 2, 2, 10, 0, 0)), "zondag 31 januari");
        }

        [TestMethod]
        public void DescribeInvalidAppointmentTime_Weekend_SaysWorkingDays()
        {
            StringAssert.Contains(Describe(new DateTime(2027, 1, 16, 10, 0, 0)), "werkdagen");
        }

        [TestMethod]
        [DataRow(8, 45)]
        [DataRow(17, 0)]
        public void DescribeInvalidAppointmentTime_OutsideWorkingHours_SaysBetween9And17(int hour, int minute)
        {
            Assert.AreEqual(
                "Kies een starttijd tussen 09:00 en 17:00.",
                Describe(new DateTime(2027, 1, 12, hour, minute, 0)));
        }

        [TestMethod]
        public void DescribeInvalidAppointmentTime_EndsAfter17_SaysLatestStart()
        {
            var reason = Describe(new DateTime(2027, 1, 12, 16, 30, 0), minutes: 60);

            StringAssert.Contains(reason, "60 minuten");
            StringAssert.Contains(reason, "17:30");
            StringAssert.Contains(reason, "uiterlijk om 16:00");
        }

        [TestMethod]
        public void DescribeInvalidAppointmentTime_AgreesWithIsValidAppointmentTime()
        {
            for (var start = WindowStart.AddDays(-2); start < WindowEnd.AddDays(2); start = start.AddMinutes(45))
            {
                var end = start.AddMinutes(60);
                Assert.AreEqual(
                    PlanningService.IsValidAppointmentTime(start, end, WindowStart, WindowEnd),
                    PlanningService.DescribeInvalidAppointmentTime(start, end, WindowStart, WindowEnd) == null,
                    $"Start {start:yyyy-MM-dd HH:mm}");
            }
        }

        #endregion
    }
}
