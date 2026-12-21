
using Moq;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services;
using Server.Services.InterFaces;

namespace Server.Tests.Tests.Unit
{
    /// <summary>
    /// Tests the appointment creation logic.
    /// Automatic planning is delegated to IPlanningService.
    /// Availability and overlap checks are tested separately in PlanningServiceTests.
    /// </summary>
    [TestClass]
    public class AppointmentServiceTests
    {
        private Mock<IAppointmentRepository> _repositoryMock = null!;
        private Mock<IPlanningService> _planningServiceMock = null!;
        private Mock<IPlanningRepository> _planningRepositoryMock = null!;
        private Mock<ICalculateService> _calculateServiceMock = null!;
        private Mock<IAppointmentNotificationService> _notificationServiceMock = null!;

        private AppointmentService _sut = null!;

        private static readonly DateTime Start = new(2027, 1, 12, 10, 0, 0);
        private static readonly DateTime End = new(2027, 1, 12, 11, 0, 0);

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IAppointmentRepository>();
            _planningServiceMock = new Mock<IPlanningService>();
            _planningRepositoryMock = new Mock<IPlanningRepository>();
            _calculateServiceMock = new Mock<ICalculateService>();
            _notificationServiceMock = new Mock<IAppointmentNotificationService>();

            _sut = new AppointmentService(_repositoryMock.Object, _planningServiceMock.Object,
                _planningRepositoryMock.Object, _calculateServiceMock.Object,
                _notificationServiceMock.Object);

            _planningServiceMock.Setup(p => p.FindSlotForReferralAsync(It.IsAny<Referral>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new SpecialistAppointmentDTO { SpecialistId = 2, StartTime = Start, EndTime = End });
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(20))
                .ReturnsAsync(new Specialist { Id = 5, UserId = 20 });
            _planningRepositoryMock.Setup(r => r.GetByIdAsync(1))
                .ReturnsAsync(new Patient { Id = 1 });
            _calculateServiceMock.Setup(c => c.CalculateAppointmentEndTime(It.IsAny<DateTime>(), "KNO002"))
                .ReturnsAsync(End);
            _repositoryMock.Setup(r => r.InSerializableTransactionAsync(It.IsAny<Func<Task<Appointment>>>()))
                .Returns((Func<Task<Appointment>> work) => work());
            _repositoryMock.Setup(r => r.CreateAsync(It.IsAny<CreateAppointmentDTO>()))
                .ReturnsAsync(new Appointment { Id = 7 });
        }

        private static CreateManualAppointmentRequestDTO CreateValidManualDto() => new()
        {
            PatientId = 1,
            StartTime = Start,
            TreatmentCode = "KNO002"
        };

        private void VerifyNoFollowUpCreated() =>
            _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<CreateAppointmentDTO>()), Times.Never);

        [TestMethod]
        public async Task CreateManualAppointmentAsSpecialist_SavesCodeAndSlotForPatientWithoutGp()
        {
            var dto = CreateValidManualDto();
            dto.StartTime = DateTime.SpecifyKind(Start, DateTimeKind.Utc);

            var result = await _sut.CreateManualAppointmentAsSpecialistAsync(20, dto);

            Assert.AreEqual(7, result.Id);
            _calculateServiceMock.Verify(c => c.CalculateAppointmentEndTime(
                It.Is<DateTime>(time => time == Start && time.Kind == DateTimeKind.Unspecified), "KNO002"), Times.Once);
            _planningServiceMock.Verify(p => p.GetSlotUnavailableReasonAsync(5, Start, End), Times.Once);
            _repositoryMock.Verify(r => r.CreateAsync(It.Is<CreateAppointmentDTO>(a =>
                a.PatientId == 1 && a.SpecialistId == 5 && a.StartTime == Start && a.EndTime == End &&
                a.TreatmentCode == "KNO002")), Times.Once);
            _repositoryMock.Verify(r => r.CreateForReferralAsync(It.IsAny<Referral>(),
                It.IsAny<SpecialistAppointmentDTO>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task CreateManualAppointmentAsSpecialist_ValidDto_SendsAppointmentNotification()
        {
            var result = await _sut.CreateManualAppointmentAsSpecialistAsync(20, CreateValidManualDto());

            _notificationServiceMock.Verify(n => n.SendCreatedAsync(result), Times.Once);
        }

        [TestMethod]
        public async Task CreateManualAppointmentAsSpecialist_UnknownPatient_CreatesNothing()
        {
            var dto = CreateValidManualDto();
            dto.PatientId = 99;

            var error = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => _sut.CreateManualAppointmentAsSpecialistAsync(20, dto));

            Assert.AreEqual("De patiënt bestaat niet.", error.Message);
            VerifyNoFollowUpCreated();
        }

        [TestMethod]
        public async Task CreateManualAppointmentAsSpecialist_OverlappingAppointment_CreatesNothing()
        {
            _planningServiceMock.Setup(p => p.GetSlotUnavailableReasonAsync(5, Start, End))
                .ReturnsAsync("U bent niet beschikbaar.");

            var error = await Assert.ThrowsExactlyAsync<SlotUnavailableException>(
                () => _sut.CreateManualAppointmentAsSpecialistAsync(20, CreateValidManualDto()));

            Assert.AreEqual("U bent niet beschikbaar.", error.Message);
            VerifyNoFollowUpCreated();
        }

        #region Schedule existing referral tests

        private static Referral CreateSavedReferral() => new()
        {
            Id = 11,
            PatientId = 1,
            Specialism = Specialism.KNO,
            Reason = "Oorpijn",
            Urgency = ReferralUrgency.Urgent,
            TreatmentCode = "KNO002",
            Status = ReferralStatus.Open
        };

        [TestMethod]
        public async Task ScheduleReferral_FreeSlot_LinksAppointmentToTheSameReferral()
        {
            var referral = CreateSavedReferral();
            _repositoryMock
                .Setup(r => r.CreateForReferralAsync(referral, It.IsAny<SpecialistAppointmentDTO>(), CancellationToken.None))
                .ReturnsAsync(new Appointment { Id = 9, ReferralId = 11 });

            var result = await _sut.ScheduleReferralAsync(referral);

            Assert.AreEqual(9, result!.Id);
            _planningServiceMock.Verify(p => p.FindSlotForReferralAsync(referral, CancellationToken.None), Times.Once);
            _repositoryMock.Verify(r => r.CreateForReferralAsync(referral, It.Is<SpecialistAppointmentDTO>(slot =>
                slot.SpecialistId == 2 && slot.StartTime == Start && slot.EndTime == End), CancellationToken.None), Times.Once);
            VerifyNoFollowUpCreated();
        }

        [TestMethod]
        public async Task ScheduleReferral_FreeSlot_SendsAppointmentNotification()
        {
            var referral = CreateSavedReferral();
            var appointment = new Appointment { Id = 9 };
            _repositoryMock
                .Setup(r => r.CreateForReferralAsync(referral, It.IsAny<SpecialistAppointmentDTO>(), CancellationToken.None))
                .ReturnsAsync(appointment);

            await _sut.ScheduleReferralAsync(referral);

            _notificationServiceMock.Verify(n => n.SendCreatedAsync(appointment), Times.Once);
        }

        [TestMethod]
        public async Task ScheduleReferral_NoFreeSlot_ReturnsNullAndCreatesNothing()
        {
            _planningServiceMock
                .Setup(p => p.FindSlotForReferralAsync(It.IsAny<Referral>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((SpecialistAppointmentDTO?)null);

            var result = await _sut.ScheduleReferralAsync(CreateSavedReferral());

            Assert.IsNull(result);
            _repositoryMock.Verify(r => r.CreateForReferralAsync(It.IsAny<Referral>(),
                It.IsAny<SpecialistAppointmentDTO>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task ScheduleReferral_SlotTakenMeanwhile_SearchesAgain()
        {
            var referral = CreateSavedReferral();
            _repositoryMock
                .SetupSequence(r => r.CreateForReferralAsync(referral, It.IsAny<SpecialistAppointmentDTO>(), CancellationToken.None))
                .ThrowsAsync(new SlotUnavailableException("Bezet"))
                .ReturnsAsync(new Appointment { Id = 10 });

            var result = await _sut.ScheduleReferralAsync(referral);

            Assert.AreEqual(10, result!.Id);
            _planningServiceMock.Verify(p => p.FindSlotForReferralAsync(referral, CancellationToken.None), Times.Exactly(2));
        }

        [TestMethod]
        public async Task ScheduleReferral_SlotKeepsGettingTaken_GivesUpAfterThreeTries()
        {
            _repositoryMock
                .Setup(r => r.CreateForReferralAsync(It.IsAny<Referral>(), It.IsAny<SpecialistAppointmentDTO>(),
                    It.IsAny<CancellationToken>()))
                .ThrowsAsync(new SlotUnavailableException("Bezet"));

            var result = await _sut.ScheduleReferralAsync(CreateSavedReferral());

            Assert.IsNull(result);
            _repositoryMock.Verify(r => r.CreateForReferralAsync(It.IsAny<Referral>(),
                It.IsAny<SpecialistAppointmentDTO>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
        }

        #endregion

        #region Manual appointment by the logged-in specialist

        [TestMethod]
        public async Task CreateManualAppointmentAsSpecialist_UserWithoutSpecialist_ThrowsAndCreatesNothing()
        {
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(99)).ReturnsAsync((Specialist?)null);

            var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => _sut.CreateManualAppointmentAsSpecialistAsync(99, CreateValidManualDto()));

            Assert.AreEqual("De specialist bestaat niet.", exception.Message);
            VerifyNoFollowUpCreated();
        }

        #endregion

        #region Checking a manual appointment time before saving

        [TestMethod]
        public async Task CheckManualAppointmentTime_AvailableTime_ReturnsNull()
        {
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(20))
                .ReturnsAsync(new Specialist { Id = 5, UserId = 20 });

            var result = await _sut.CheckManualAppointmentTimeAsync(20, Start, "KNO002");

            Assert.IsNull(result);
            _planningServiceMock.Verify(p => p.GetSlotUnavailableReasonAsync(5, Start, End), Times.Once);
            VerifyNoFollowUpCreated();
        }

        [TestMethod]
        public async Task CheckManualAppointmentTime_UnavailableTime_ReturnsReason()
        {
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(20))
                .ReturnsAsync(new Specialist { Id = 5, UserId = 20 });
            _planningServiceMock.Setup(p => p.GetSlotUnavailableReasonAsync(5, Start, End))
                .ReturnsAsync("Kies een starttijd tussen 09:00 en 17:00.");

            var result = await _sut.CheckManualAppointmentTimeAsync(20, Start, "KNO002");

            Assert.AreEqual("Kies een starttijd tussen 09:00 en 17:00.", result);
            VerifyNoFollowUpCreated();
        }

        [TestMethod]
        public async Task CheckManualAppointmentTime_UserWithoutSpecialist_Throws()
        {
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(99)).ReturnsAsync((Specialist?)null);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => _sut.CheckManualAppointmentTimeAsync(99, Start, "KNO002"));
        }

        #endregion
    }
}
