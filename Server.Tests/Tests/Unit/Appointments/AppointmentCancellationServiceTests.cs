using Server.Services.Interfaces.Claims;
using Moq;
using Server.Exceptions;
using Server.Repositories.Interfaces;
using Server.Services;
using Server.Services.Interfaces;
using Server.Tests.Utils;
using Server.Utils;

namespace Server.Tests.Tests.Unit.Appointments
{
    /// <summary>
    /// Unit tests for cancelling appointments (AFS-04a).
    /// The clock is fixed on Monday 11 January 2027 12:00 (Dutch time), so the 24-hour rule is predictable.
    /// Seed of the mocks: patient 1 (user 10), specialist 2 (user 20) and a second specialist 3 (user 30).
    /// </summary>
    [TestClass]
    public class AppointmentCancellationServiceTests : TestBase
    {
        private static readonly DateTime Now = new(2027, 1, 11, 12, 0, 0);

        private const int PatientUserId = 10;
        private const int PatientId = 1;
        private const int OtherPatientUserId = 11;
        private const int OtherPatientId = 4;
        private const int SpecialistUserId = 20;
        private const int SpecialistId = 2;
        private const int OtherSpecialistUserId = 30;
        private const int OtherSpecialistId = 3;
        private const int EmployeeUserId = 40;

        private Mock<IAppointmentRepository> _repositoryMock = null!;
        private Mock<IPlanningRepository> _planningRepositoryMock = null!;
        private Mock<IClaimService> _claimServiceMock = null!;
        private AppointmentService _sut = null!;

        private Appointment _savedAppointment = null!;
        private bool _saved;
        private Appointment _arranged = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IAppointmentRepository>();
            _planningRepositoryMock = new Mock<IPlanningRepository>();
            _claimServiceMock = new Mock<IClaimService>();

            _sut = new AppointmentService(
                _repositoryMock.Object,
                new Mock<IPlanningService>().Object,
                _planningRepositoryMock.Object,
                new Mock<ICalculateService>().Object,
                _claimServiceMock.Object,
                new Mock<IAppointmentNotificationService>().Object,
                TestNotificationOptions.Create(),
                FixedTimeProvider.AtDutchTime(Now));

            _repositoryMock.Setup(r => r.GetPatientIdByUserIdAsync(PatientUserId)).ReturnsAsync(PatientId);
            _repositoryMock.Setup(r => r.GetPatientIdByUserIdAsync(OtherPatientUserId)).ReturnsAsync(OtherPatientId);
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(SpecialistUserId))
                .ReturnsAsync(new Specialist { Id = SpecialistId, UserId = SpecialistUserId });
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(OtherSpecialistUserId))
                .ReturnsAsync(new Specialist { Id = OtherSpecialistId, UserId = OtherSpecialistUserId });

            _saved = false;
            _repositoryMock
                .Setup(r => r.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()))
                .Returns((Func<Task> work) => work());
            _repositoryMock
                .Setup(r => r.SaveChangesAsync())
                .Callback(() =>
                {
                    _saved = true;
                    _savedAppointment = _arranged;
                })
                .Returns(Task.CompletedTask);
        }

        /// <summary>Puts an appointment of patient 1 with specialist 2 in the mocked repository.</summary>
        private Appointment ArrangeAppointment(DateTime start, AppointmentStatus status = AppointmentStatus.Ingepland)
        {
            var appointment = new Appointment
            {
                Id = 7,
                PatientId = PatientId,
                SpecialistId = SpecialistId,
                // Stored in UTC; the test times are Dutch times.
                StartTime = ConvertDateTimeTo.UtcTime(start),
                EndTime = ConvertDateTimeTo.UtcTime(start.AddHours(1)),
                Status = status
            };

            _repositoryMock.Setup(r => r.GetForChangeAsync(7)).ReturnsAsync(appointment);
            _arranged = appointment;
            return appointment;
        }

        private void AssertNothingSaved() => Assert.IsFalse(_saved, "Er is toch iets opgeslagen.");

        #region AC-AFS-04a_1 – Medewerker annuleert een afspraak

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        public async Task Cancel_AsEmployee_FutureAppointment_StatusBecomesGeannuleerd()
        {
            ArrangeAppointment(Now.AddDays(1));

            var result = await _sut.CancelAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, false);

            Assert.AreEqual(nameof(AppointmentStatus.Geannuleerd), result.Status);
            Assert.AreEqual(AppointmentStatus.Geannuleerd, _savedAppointment.Status);
            Assert.IsFalse(result.CostsForPatient, "Als een medewerker annuleert, betaalt de patiënt niets.");
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        public async Task Cancel_AsEmployee_WithinTwentyFourHours_NoConfirmationAndNoCosts()
        {
            ArrangeAppointment(Now.AddHours(2));

            var result = await _sut.CancelAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, false);

            Assert.AreEqual(AppointmentStatus.Geannuleerd, _savedAppointment.Status);
            Assert.IsFalse(result.CostsForPatient);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_2")]
        [DataRow(AppointmentStatus.Geannuleerd)]
        [DataRow(AppointmentStatus.TeLaatGeannuleerd)]
        [DataRow(AppointmentStatus.Voltooid)]
        public async Task Cancel_AppointmentThatIsNotPlanned_IsRefusedAndNothingSaved(AppointmentStatus status)
        {
            ArrangeAppointment(Now.AddDays(1), status);

            await Assert.ThrowsExactlyAsync<AppointmentNotChangeableException>(() =>
                _sut.CancelAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, false));

            AssertNothingSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_3")]
        [DataRow(UserRole.Huisarts)]
        [DataRow(UserRole.Systeembeheerder)]
        public async Task Cancel_RoleWithoutPermission_IsForbidden(UserRole role)
        {
            ArrangeAppointment(Now.AddDays(1));

            var exception = await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
                _sut.CancelAppointmentAsync(7, 99, role, false));

            Assert.AreEqual("U heeft geen toegang om afspraken te annuleren.", exception.Message);
            AssertNothingSaved();
        }

        [TestMethod]
        public async Task Cancel_UnknownAppointment_ThrowsKeyNotFound()
        {
            _repositoryMock.Setup(r => r.GetForChangeAsync(404)).ReturnsAsync((Appointment?)null);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                _sut.CancelAppointmentAsync(404, EmployeeUserId, UserRole.Ziekenhuismedewerker, false));
        }

        #endregion

        #region AC-AFS-04a_2 – Afspraak in het verleden

        [TestMethod]
        [TestCategory("TC-AFS-04a_2_3")]
        [DataRow(UserRole.Ziekenhuismedewerker, EmployeeUserId)]
        [DataRow(UserRole.Specialist, SpecialistUserId)]
        [DataRow(UserRole.Patient, PatientUserId)]
        public async Task Cancel_AppointmentInThePast_IsRefusedForEveryRole(UserRole role, int userId)
        {
            ArrangeAppointment(Now.AddDays(-1));

            await Assert.ThrowsExactlyAsync<AppointmentNotChangeableException>(() =>
                _sut.CancelAppointmentAsync(7, userId, role, true));

            AssertNothingSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_2_2")]
        public async Task Cancel_AppointmentThatStartsRightNow_IsRefused()
        {
            ArrangeAppointment(Now);

            await Assert.ThrowsExactlyAsync<AppointmentNotChangeableException>(() =>
                _sut.CancelAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, false));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_2_2")]
        public async Task Cancel_AppointmentThatStartsInOneMinute_IsAllowed()
        {
            ArrangeAppointment(Now.AddMinutes(1));

            await _sut.CancelAppointmentAsync(7, EmployeeUserId, UserRole.Ziekenhuismedewerker, false);

            Assert.AreEqual(AppointmentStatus.Geannuleerd, _savedAppointment.Status);
        }

        #endregion

        #region AC-AFS-04a_3 – Specialist annuleert eigen afspraken

        [TestMethod]
        [TestCategory("TC-AFS-04a_3_1")]
        public async Task Cancel_AsSpecialist_OwnAppointmentTomorrow_IsCancelledWithoutCosts()
        {
            ArrangeAppointment(Now.AddHours(20));

            var result = await _sut.CancelAppointmentAsync(7, SpecialistUserId, UserRole.Specialist, false);

            Assert.AreEqual(AppointmentStatus.Geannuleerd, _savedAppointment.Status);
            Assert.IsFalse(result.CostsForPatient);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_3_2")]
        public async Task Cancel_AsSpecialist_AppointmentOfOtherSpecialist_LooksUnknown()
        {
            ArrangeAppointment(Now.AddDays(2));

            var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                _sut.CancelAppointmentAsync(7, OtherSpecialistUserId, UserRole.Specialist, false));

            Assert.AreEqual("De afspraak bestaat niet.", exception.Message);
            AssertNothingSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_3_2")]
        public async Task Cancel_AsSpecialistUserWithoutSpecialistRecord_LooksUnknown()
        {
            ArrangeAppointment(Now.AddDays(2));
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(77)).ReturnsAsync((Specialist?)null);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                _sut.CancelAppointmentAsync(7, 77, UserRole.Specialist, false));
        }

        #endregion

        #region AC-AFS-04a_4 – Patiënt annuleert op tijd

        [TestMethod]
        [TestCategory("TC-AFS-04a_4_1")]
        public async Task Cancel_AsPatient_ThreeDaysAhead_IsCancelledWithoutCosts()
        {
            ArrangeAppointment(Now.AddDays(3));

            var result = await _sut.CancelAppointmentAsync(7, PatientUserId, UserRole.Patient, false);

            Assert.AreEqual(nameof(AppointmentStatus.Geannuleerd), result.Status);
            Assert.IsFalse(result.CostsForPatient);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_4_2")]
        public async Task Cancel_AsPatient_ExactlyTwentyFourHoursAhead_CountsAsOnTime()
        {
            ArrangeAppointment(Now.AddHours(24));

            await _sut.CancelAppointmentAsync(7, PatientUserId, UserRole.Patient, false);

            Assert.AreEqual(AppointmentStatus.Geannuleerd, _savedAppointment.Status);
        }

        #endregion

        #region AC-AFS-04a_5 – Patiënt annuleert binnen 24 uur

        [TestMethod]
        [TestCategory("TC-AFS-04a_5_4")]
        public async Task Cancel_AsPatient_WithinTwentyFourHoursWithoutConfirmation_AsksForConfirmation()
        {
            ArrangeAppointment(Now.AddHours(3));

            var exception = await Assert.ThrowsExactlyAsync<LateCancellationConfirmationRequiredException>(() =>
                _sut.CancelAppointmentAsync(7, PatientUserId, UserRole.Patient, false));

            StringAssert.Contains(exception.Message, "kosten");
            AssertNothingSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_5_1")]
        public async Task Cancel_AsPatient_WithinTwentyFourHoursConfirmed_IsMarkedTeLaatGeannuleerd()
        {
            ArrangeAppointment(Now.AddHours(3));

            var result = await _sut.CancelAppointmentAsync(7, PatientUserId, UserRole.Patient, true);

            Assert.AreEqual(nameof(AppointmentStatus.TeLaatGeannuleerd), result.Status);
            Assert.AreEqual(AppointmentStatus.TeLaatGeannuleerd, _savedAppointment.Status);
            Assert.IsTrue(result.CostsForPatient, "De kosten van een late annulering komen bij de patiënt (DEC-04).");
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_5_3")]
        public async Task Cancel_AsPatient_OneMinuteLessThanTwentyFourHours_IsLate()
        {
            ArrangeAppointment(Now.AddHours(24).AddMinutes(-1));

            await Assert.ThrowsExactlyAsync<LateCancellationConfirmationRequiredException>(() =>
                _sut.CancelAppointmentAsync(7, PatientUserId, UserRole.Patient, false));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_4_1")]
        public async Task Cancel_AsPatient_OnTimeWithConfirmationFlag_StillWithoutCosts()
        {
            ArrangeAppointment(Now.AddDays(3));

            await _sut.CancelAppointmentAsync(7, PatientUserId, UserRole.Patient, true);

            Assert.AreEqual(AppointmentStatus.Geannuleerd, _savedAppointment.Status);
        }

        #endregion

        #region AC-AFS-04a_6 – Niet de afspraak van een ander

        [TestMethod]
        [TestCategory("TC-AFS-04a_6_1")]
        public async Task Cancel_AsPatient_AppointmentOfOtherPatient_LooksUnknown()
        {
            ArrangeAppointment(Now.AddDays(3));

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                _sut.CancelAppointmentAsync(7, OtherPatientUserId, UserRole.Patient, true));

            AssertNothingSaved();
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_6_1")]
        public async Task Cancel_AsPatientUserWithoutPatientRecord_LooksUnknown()
        {
            ArrangeAppointment(Now.AddDays(3));
            _repositoryMock.Setup(r => r.GetPatientIdByUserIdAsync(55)).ReturnsAsync((int?)null);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                _sut.CancelAppointmentAsync(7, 55, UserRole.Patient, true));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_6_1")]
        public async Task Cancel_AsOtherPatient_PastAppointment_LooksUnknownBeforeStateIsChecked()
        {
            // Een andere patiënt mag niet eens te weten komen of de afspraak bestaat of al geweest is.
            ArrangeAppointment(Now.AddDays(-1));

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                _sut.CancelAppointmentAsync(7, OtherPatientUserId, UserRole.Patient, true));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_6_1")]
        public async Task Cancel_AppointmentOfOtherPatient_GivesTheSameErrorAsAnUnknownId()
        {
            // 2.5 / 6.1: otherwise a patient can find out which appointment ids exist by trying ids.
            ArrangeAppointment(Now.AddDays(3));
            _repositoryMock.Setup(r => r.GetForChangeAsync(8)).ReturnsAsync((Appointment?)null);

            var unknown = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                _sut.CancelAppointmentAsync(8, PatientUserId, UserRole.Patient, true));
            var ofOtherPatient = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() =>
                _sut.CancelAppointmentAsync(7, OtherPatientUserId, UserRole.Patient, true));

            Assert.AreEqual(unknown.Message, ofOtherPatient.Message);
        }

        #endregion

        #region Overzicht (zichtbaarheid voor patiënt, specialist en medewerker)

        private static AppointmentOverviewItemDTO Item(DateTime start, string status = nameof(AppointmentStatus.Ingepland)) => new()
        {
            Id = 1,
            StartTime = ConvertDateTimeTo.UtcTime(start),
            EndTime = ConvertDateTimeTo.UtcTime(start.AddHours(1)),
            Status = status,
            PatientName = "Patiënt",
            SpecialistName = "Specialist",
            Specialism = "KNO"
        };

        private void ArrangeOverview(params AppointmentOverviewItemDTO[] items) =>
            _repositoryMock
                .Setup(r => r.GetOverviewAsync(It.IsAny<int?>(), It.IsAny<int?>(), It.IsAny<DateTime?>(), It.IsAny<DateTime?>()))
                .ReturnsAsync(items.ToList());

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        public async Task GetAppointments_AsPatient_OnlyAsksRepositoryForOwnAppointments()
        {
            ArrangeOverview();

            await _sut.GetAppointmentsAsync(PatientUserId, UserRole.Patient, null, null);

            _repositoryMock.Verify(r => r.GetOverviewAsync(PatientId, null, It.IsAny<DateTime?>(), It.IsAny<DateTime?>()), Times.Once);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_3_2")]
        public async Task GetAppointments_AsSpecialist_OnlyAsksRepositoryForOwnAppointments()
        {
            ArrangeOverview();

            await _sut.GetAppointmentsAsync(SpecialistUserId, UserRole.Specialist, null, null);

            _repositoryMock.Verify(r => r.GetOverviewAsync(null, SpecialistId, It.IsAny<DateTime?>(), It.IsAny<DateTime?>()), Times.Once);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        public async Task GetAppointments_AsEmployee_AsksRepositoryForAllAppointments()
        {
            ArrangeOverview();

            await _sut.GetAppointmentsAsync(EmployeeUserId, UserRole.Ziekenhuismedewerker, null, null);

            _repositoryMock.Verify(r => r.GetOverviewAsync(null, null, It.IsAny<DateTime?>(), It.IsAny<DateTime?>()), Times.Once);
        }

        [TestMethod]
        [DataRow(UserRole.Huisarts)]
        [DataRow(UserRole.Systeembeheerder)]
        public async Task GetAppointments_RoleWithoutAccess_IsForbidden(UserRole role)
        {
            await Assert.ThrowsExactlyAsync<UnauthorizedAccessException>(() =>
                _sut.GetAppointmentsAsync(99, role, null, null));
        }

        [TestMethod]
        public async Task GetAppointments_PeriodEndingBeforeItStarts_IsRejected()
        {
            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                _sut.GetAppointmentsAsync(EmployeeUserId, UserRole.Ziekenhuismedewerker, Now, Now.AddDays(-1)));
        }

        [TestMethod]
        public async Task GetAppointments_PeriodLongerThanOneYear_IsRejected()
        {
            await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                _sut.GetAppointmentsAsync(EmployeeUserId, UserRole.Ziekenhuismedewerker, Now, Now.AddDays(400)));
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_2_1")]
        public async Task GetAppointments_PastAppointment_CannotBeCancelled()
        {
            ArrangeOverview(Item(Now.AddDays(-1)));

            var items = await _sut.GetAppointmentsAsync(EmployeeUserId, UserRole.Ziekenhuismedewerker, null, null);

            Assert.IsFalse(items.Single().CanCancel);
            Assert.IsFalse(items.Single().CanReschedule);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_2")]
        public async Task GetAppointments_CancelledAppointment_CannotBeCancelledAgain()
        {
            ArrangeOverview(Item(Now.AddDays(1), nameof(AppointmentStatus.Geannuleerd)));

            var items = await _sut.GetAppointmentsAsync(EmployeeUserId, UserRole.Ziekenhuismedewerker, null, null);

            Assert.IsFalse(items.Single().CanCancel);
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_5_1")]
        public async Task GetAppointments_AsPatient_AppointmentWithinTwentyFourHours_IsMarkedAsLateCancellation()
        {
            ArrangeOverview(Item(Now.AddHours(3)), Item(Now.AddDays(3)));

            var items = await _sut.GetAppointmentsAsync(PatientUserId, UserRole.Patient, null, null);

            Assert.IsTrue(items[0].CanCancel);
            Assert.IsTrue(items[0].CancellationIsLate);
            Assert.IsFalse(items[1].CancellationIsLate);
            Assert.IsFalse(items[0].CanReschedule, "Een patiënt mag geen afspraken verzetten.");
        }

        [TestMethod]
        [TestCategory("TC-AFS-04a_3_1")]
        public async Task GetAppointments_AsSpecialist_WithinTwentyFourHours_IsNotALateCancellation()
        {
            ArrangeOverview(Item(Now.AddHours(3)));

            var items = await _sut.GetAppointmentsAsync(SpecialistUserId, UserRole.Specialist, null, null);

            Assert.IsTrue(items.Single().CanCancel);
            Assert.IsFalse(items.Single().CancellationIsLate);
        }

        #endregion
    }
}
