
using Moq;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;
using Server.Utils;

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
        private Mock<IClaimService> _claimServiceMock = null!;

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
            _claimServiceMock = new Mock<IClaimService>();

            _sut = new AppointmentService(
                _repositoryMock.Object,
                _planningServiceMock.Object,
                _planningRepositoryMock.Object,
                _calculateServiceMock.Object,
                _claimServiceMock.Object);

            // Standaard succespad voor automatische afspraken.
            _planningServiceMock
                .Setup(p => p.SetSpecialistForAppointment(It.IsAny<AppointmentAutomaticRequestDTO>()))
                .ReturnsAsync(new SpecialistAppointmentDTO
                {
                    SpecialistId = 2,
                    StartTime = Start,
                    EndTime = End
                });

            _planningRepositoryMock
                .Setup(r => r.GetByIdAsync(1))
                .ReturnsAsync(new Patient
                {
                    Id = 1,
                    GeneralPractitionerId = 3
                });

            _planningServiceMock
                .Setup(p => p.IsSlotAvailableAsync(
                    It.IsAny<int>(),
                    It.IsAny<DateTime>(),
                    It.IsAny<DateTime>()))
                .ReturnsAsync(true);

            _repositoryMock
                .Setup(r => r.CreateWithReferralAsync(
                    It.IsAny<CreateAppointmentDTO>(),
                    It.IsAny<CreateReferralRequestDTO>()))
                .ReturnsAsync(new Appointment { Id = 7 });

            _repositoryMock
                .Setup(r => r.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()))
                .Returns((Func<Task> action) => action());

            // Standaard succespad voor handmatige afspraken.
            _calculateServiceMock
                .Setup(c => c.CalculateAppointmentEndTime(
                    It.IsAny<DateTime>(),
                    It.IsAny<string>()))
                .ReturnsAsync(End);

            _planningServiceMock
                .Setup(p => p.IsSlotAvailableAsync(
                    It.IsAny<int>(),
                    It.IsAny<DateTime>(),
                    It.IsAny<DateTime>()))
                .ReturnsAsync(true);
        }

        private static AppointmentAutomaticRequestDTO CreateValidDto() => new()
        {
            PatientId = 1,
            Specialism = Specialism.KNO,
            PreferredSpecialistId = 2,
            Reason = "Oorpijn",
            Questionnaire = "Vragenlijst",
            Urgency = ReferralUrgency.Regulier,
            TreatmentCode = "KNO002"
        };

        private static CreateAppointmentWithReferralRequestDTO CreateValidManualDto() => new()
        {
            PatientId = 1,
            SpecialistId = 2,
            StartTime = Start,
            Specialism = Specialism.KNO,
            Reason = "Oorpijn",
            Questionnaire = "Vragenlijst",
            Urgency = ReferralUrgency.Regulier,
            TreatmentCode = "KNO002"
        };

        private void VerifyNothingCreated() =>
            _repositoryMock.Verify(r => r.CreateWithReferralAsync(
                It.IsAny<CreateAppointmentDTO>(),
                It.IsAny<CreateReferralRequestDTO>()), Times.Never);

        #region Automatic appointment tests

        [TestMethod]
        public async Task CreateAppointment_ValidDto_ReturnsAppointmentFromRepository()
        {
            var result = await _sut.CreateAutomaticAppointment(CreateValidDto());

            Assert.AreEqual(7, result.Id);
        }

        [TestMethod]
        public async Task CreateAppointment_ValidDto_AsksPlanningServiceForSpecialistAndTime()
        {
            var dto = CreateValidDto();

            await _sut.CreateAutomaticAppointment(dto);

            _planningServiceMock.Verify(
                p => p.SetSpecialistForAppointment(dto),
                Times.Once);
        }

        [TestMethod]
        public async Task CreateAppointment_ValidDto_UsesSpecialistAndTimesChosenByPlanning()
        {
            var chosenStart = new DateTime(2027, 1, 13, 14, 0, 0);
            var chosenEnd = new DateTime(2027, 1, 13, 14, 30, 0);

            _planningServiceMock
                .Setup(p => p.SetSpecialistForAppointment(It.IsAny<AppointmentAutomaticRequestDTO>()))
                .ReturnsAsync(new SpecialistAppointmentDTO
                {
                    SpecialistId = 5,
                    StartTime = chosenStart,
                    EndTime = chosenEnd
                });

            await _sut.CreateAutomaticAppointment(CreateValidDto());

            var expectedStart = ConvertDateTimeTo.UtcTime(chosenStart);
            var expectedEnd = ConvertDateTimeTo.UtcTime(chosenEnd);

            _repositoryMock.Verify(r => r.CreateWithReferralAsync(
                It.Is<CreateAppointmentDTO>(a =>
                    a.PatientId == 1
                    && a.SpecialistId == 5
                    && a.StartTime == expectedStart
                    && a.EndTime == expectedEnd),
                It.IsAny<CreateReferralRequestDTO>()), Times.Once);
        }

        [TestMethod]
        public async Task CreateAppointment_ValidDto_CreatesReferralWithMappedFields()
        {
            await _sut.CreateAutomaticAppointment(CreateValidDto());

            _repositoryMock.Verify(r => r.CreateWithReferralAsync(
                It.IsAny<CreateAppointmentDTO>(),
                It.Is<CreateReferralRequestDTO>(d =>
                    d.PatientId == 1
                    && d.GeneralPractitionerId == 3
                    && d.Specialism == Specialism.KNO
                    && d.PreferredSpecialistId == 2
                    && d.Reason == "Oorpijn"
                    && d.Questionnaire == "Vragenlijst"
                    && d.Urgency == ReferralUrgency.Regulier
                    && d.TreatmentCode == "KNO002")), Times.Once);
        }

        [TestMethod]
        public async Task CreateAppointment_NoPreferredSpecialist_ReferralKeepsNoPreference()
        {
            var dto = CreateValidDto();
            dto.PreferredSpecialistId = null;

            await _sut.CreateAutomaticAppointment(dto);

            _repositoryMock.Verify(r => r.CreateWithReferralAsync(
                It.Is<CreateAppointmentDTO>(a => a.SpecialistId == 2),
                It.Is<CreateReferralRequestDTO>(d => d.PreferredSpecialistId == null)), Times.Once);
        }

        [TestMethod]
        public async Task CreateAppointment_UnknownPatient_ThrowsAndCreatesNothing()
        {
            _planningRepositoryMock
                .Setup(r => r.GetByIdAsync(1))
                .ReturnsAsync((Patient?)null);

            var exception = await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.CreateAutomaticAppointment(CreateValidDto()));

            Assert.Contains("patiënt", exception.Message);
            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CreateAppointment_PlanningFindsNoSpecialist_ThrowsAndCreatesNothing()
        {
            _planningServiceMock
                .Setup(p => p.SetSpecialistForAppointment(It.IsAny<AppointmentAutomaticRequestDTO>()))
                .ThrowsAsync(new SlotUnavailableException("Geen beschikbare specialist gevonden."));

            await Assert.ThrowsAsync<SlotUnavailableException>(
                () => _sut.CreateAutomaticAppointment(CreateValidDto()));

            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CreateAppointment_UnknownTreatmentCode_ThrowsAndCreatesNothing()
        {
            _planningServiceMock
                .Setup(p => p.SetSpecialistForAppointment(It.IsAny<AppointmentAutomaticRequestDTO>()))
                .ThrowsAsync(new KeyNotFoundException("Zorgcode ONBEKEND bestaat niet."));

            var dto = CreateValidDto();
            dto.TreatmentCode = "ONBEKEND";

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.CreateAutomaticAppointment(dto));

            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CreateAppointment_RepositoryReportsRaceCondition_ThrowsSlotUnavailable()
        {
            _repositoryMock
                .Setup(r => r.CreateWithReferralAsync(
                    It.IsAny<CreateAppointmentDTO>(),
                    It.IsAny<CreateReferralRequestDTO>()))
                .ThrowsAsync(new SlotUnavailableException("Dit tijdslot is niet meer beschikbaar."));

            await Assert.ThrowsAsync<SlotUnavailableException>(
                () => _sut.CreateAutomaticAppointment(CreateValidDto()));
        }

        #endregion

        #region Manual appointment tests

        [TestMethod]
        public async Task CreateManualAppointment_ValidDto_ReturnsAppointmentFromRepository()
        {
            var result = await _sut.CreateManualAppointment(CreateValidManualDto());

            Assert.AreEqual(7, result.Id);
        }

        [TestMethod]
        public async Task CreateManualAppointment_ValidDto_CalculatesEndTime()
        {
            var dto = CreateValidManualDto();

            await _sut.CreateManualAppointment(dto);

            _calculateServiceMock.Verify(
                c => c.CalculateAppointmentEndTime(
                    It.Is<DateTime>(d => d == Start),
                    "KNO002"),
                Times.Once);
        }

        [TestMethod]
        public async Task CreateManualAppointment_ValidDto_ChecksSpecialistAvailability()
        {
            var dto = CreateValidManualDto();

            await _sut.CreateManualAppointment(dto);

            _planningServiceMock.Verify(
                p => p.IsSlotAvailableAsync(2, Start, End),
                Times.Once);
        }

        [TestMethod]
        public async Task CreateManualAppointment_ValidDto_CreatesAppointmentWithCorrectFields()
        {
            var expectedStart = ConvertDateTimeTo.UtcTime(Start);
            var expectedEnd = ConvertDateTimeTo.UtcTime(End);

            await _sut.CreateManualAppointment(CreateValidManualDto());

            _repositoryMock.Verify(r => r.CreateWithReferralAsync(
                It.Is<CreateAppointmentDTO>(a =>
                    a.PatientId == 1
                    && a.SpecialistId == 2
                    && a.StartTime == expectedStart
                    && a.EndTime == expectedEnd),
                It.IsAny<CreateReferralRequestDTO>()), Times.Once);
        }

        [TestMethod]
        public async Task CreateManualAppointment_ValidDto_CreatesReferralWithMappedFields()
        {
            await _sut.CreateManualAppointment(CreateValidManualDto());

            _repositoryMock.Verify(r => r.CreateWithReferralAsync(
                It.IsAny<CreateAppointmentDTO>(),
                It.Is<CreateReferralRequestDTO>(d =>
                    d.PatientId == 1
                    && d.GeneralPractitionerId == 3
                    && d.Specialism == Specialism.KNO
                    && d.PreferredSpecialistId == 2
                    && d.Reason == "Oorpijn"
                    && d.Questionnaire == "Vragenlijst"
                    && d.Urgency == ReferralUrgency.Regulier
                    && d.TreatmentCode == "KNO002")), Times.Once);
        }

        [TestMethod]
        public async Task CreateManualAppointment_UnknownPatient_ThrowsAndCreatesNothing()
        {
            _planningRepositoryMock
                .Setup(r => r.GetByIdAsync(1))
                .ReturnsAsync((Patient?)null);

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.CreateManualAppointment(CreateValidManualDto()));

            _calculateServiceMock.Verify(
                c => c.CalculateAppointmentEndTime(
                    It.IsAny<DateTime>(),
                    It.IsAny<string>()),
                Times.Never);

            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CreateManualAppointment_OverlappingAppointment_ThrowsWithReasonAndCreatesNothing()
        {
            _planningServiceMock
                .Setup(p => p.IsSlotAvailableAsync(2, Start, End))
                .ReturnsAsync(false);
            _planningServiceMock
                .Setup(p => p.GetSlotUnavailableReasonAsync(2, Start, End))
                .ReturnsAsync("U bent op dit tijdstip niet beschikbaar.");

            var exception = await Assert.ThrowsAsync<SlotUnavailableException>(
                () => _sut.CreateManualAppointment(CreateValidManualDto()));

            Assert.AreEqual("U bent op dit tijdstip niet beschikbaar.", exception.Message);

            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CreateManualAppointment_UnavailableWithoutReason_ThrowsGeneralMessage()
        {
            _planningServiceMock
                .Setup(p => p.IsSlotAvailableAsync(2, Start, End))
                .ReturnsAsync(false);

            var exception = await Assert.ThrowsAsync<SlotUnavailableException>(
                () => _sut.CreateManualAppointment(CreateValidManualDto()));

            StringAssert.Contains(exception.Message, "Kies een ander tijdstip");
            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CreateManualAppointment_PatientWithoutGeneralPractitioner_ThrowsClearErrorAndCreatesNothing()
        {
            _planningRepositoryMock
                .Setup(r => r.GetByIdAsync(1))
                .ReturnsAsync(new Patient { Id = 1, GeneralPractitionerId = null });

            var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
                () => _sut.CreateManualAppointment(CreateValidManualDto()));

            StringAssert.Contains(exception.Message, "geen huisarts");
            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CreateAutomaticAppointment_PatientWithoutGeneralPractitioner_ThrowsClearErrorAndCreatesNothing()
        {
            _planningRepositoryMock
                .Setup(r => r.GetByIdAsync(1))
                .ReturnsAsync(new Patient { Id = 1, GeneralPractitionerId = null });

            var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
                () => _sut.CreateAutomaticAppointment(CreateValidDto()));

            StringAssert.Contains(exception.Message, "geen huisarts");
            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CreateManualAppointment_UtcDateTime_StoresDateTimeAsUnspecified()
        {
            var dto = CreateValidManualDto();
            dto.StartTime = DateTime.SpecifyKind(Start, DateTimeKind.Utc);
            var expectedUtcStart = ConvertDateTimeTo.UtcTime(Start);

            await _sut.CreateManualAppointment(dto);

            _planningServiceMock.Verify(
                p => p.IsSlotAvailableAsync(
                    2,
                    It.Is<DateTime>(d =>
                        d.Ticks == Start.Ticks
                        && d.Kind == DateTimeKind.Unspecified),
                    End),
                Times.Once);

            _repositoryMock.Verify(r => r.CreateWithReferralAsync(
                It.Is<CreateAppointmentDTO>(a =>
                    a.StartTime == expectedUtcStart),
                It.IsAny<CreateReferralRequestDTO>()), Times.Once);
        }

        #endregion

        #region Manual appointment by the logged-in specialist

        [TestMethod]
        public async Task CreateManualAppointmentAsSpecialist_TakesSpecialistAndSpecialismFromTheAccount()
        {
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(20))
                .ReturnsAsync(new Specialist { Id = 5, UserId = 20, Specialism = Specialism.Cardiologie });
            var dto = CreateValidManualDto();
            dto.SpecialistId = null;
            dto.Specialism = null;

            await _sut.CreateManualAppointmentAsSpecialistAsync(20, dto);

            _planningServiceMock.Verify(p => p.IsSlotAvailableAsync(5, Start, End), Times.Once);
            _repositoryMock.Verify(r => r.CreateWithReferralAsync(
                It.Is<CreateAppointmentDTO>(a => a.SpecialistId == 5),
                It.Is<CreateReferralRequestDTO>(r => r.Specialism == Specialism.Cardiologie && r.PreferredSpecialistId == 5)),
                Times.Once);
        }

        [TestMethod]
        public async Task CreateManualAppointmentAsSpecialist_UserWithoutSpecialist_ThrowsAndCreatesNothing()
        {
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(99)).ReturnsAsync((Specialist?)null);

            var exception = await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => _sut.CreateManualAppointmentAsSpecialistAsync(99, CreateValidManualDto()));

            Assert.AreEqual("De specialist bestaat niet.", exception.Message);
            VerifyNothingCreated();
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
            _planningServiceMock.Verify(p => p.IsSlotAvailableAsync(5, Start, End), Times.Once);
            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CheckManualAppointmentTime_UnavailableTime_ReturnsReason()
        {
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(20))
                .ReturnsAsync(new Specialist { Id = 5, UserId = 20 });
            _planningServiceMock.Setup(p => p.IsSlotAvailableAsync(5, Start, End)).ReturnsAsync(false);
            _planningServiceMock.Setup(p => p.GetSlotUnavailableReasonAsync(5, Start, End))
                .ReturnsAsync("Kies een starttijd tussen 09:00 en 17:00.");

            var result = await _sut.CheckManualAppointmentTimeAsync(20, Start, "KNO002");

            Assert.AreEqual("Kies een starttijd tussen 09:00 en 17:00.", result);
            VerifyNothingCreated();
        }

        [TestMethod]
        public async Task CheckManualAppointmentTime_UserWithoutSpecialist_Throws()
        {
            _planningRepositoryMock.Setup(r => r.GetSpecialistAsync(99)).ReturnsAsync((Specialist?)null);

            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(
                () => _sut.CheckManualAppointmentTimeAsync(99, Start, "KNO002"));
        }

        #endregion

        #region Specialist lookup tests

        [TestMethod]
        public async Task GetSpecialistByUserId_ExistingSpecialist_ReturnsSpecialist()
        {
            var specialist = new Specialist
            {
                Id = 2,
                UserId = 10
            };

            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(10))
                .ReturnsAsync(specialist);

            var result = await _sut.GetSpecialistByUserIdAsync(10);

            Assert.IsNotNull(result);
            Assert.AreEqual(2, result.Id);
            Assert.AreEqual(10, result.UserId);
        }

        [TestMethod]
        public async Task GetSpecialistByUserId_UnknownUser_ReturnsNull()
        {
            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(99))
                .ReturnsAsync((Specialist?)null);

            var result = await _sut.GetSpecialistByUserIdAsync(99);

            Assert.IsNull(result);
        }

        [TestMethod]
        public async Task GetSpecialistByUserId_ValidUserId_CallsRepositoryOnce()
        {
            await _sut.GetSpecialistByUserIdAsync(10);

            _planningRepositoryMock.Verify(
                r => r.GetSpecialistAsync(10),
                Times.Once);
        }

        #endregion

        #region Get appointments tests

        [TestMethod]
        public async Task GetAppointmentsForSpecialistAsync_ExistingSpecialist_ReturnsAppointments()
        {
            var specialist = new Specialist
            {
                Id = 2,
                UserId = 10
            };

            var appointments = new List<Appointment>
            {
                new() { Id = 1 },
                new() { Id = 2 }
            };

            var date = new DateOnly(2027, 1, 12);

            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(10))
                .ReturnsAsync(specialist);

            _repositoryMock
                .Setup(r => r.GetAppointmentsForSpecialistAsync(2, date))
                .ReturnsAsync(appointments);

            var result = await _sut.GetAppointmentsForSpecialistAsync(10, date);

            Assert.AreEqual(2, result.Count);
            Assert.AreEqual(1, result[0].Id);
            Assert.AreEqual(2, result[1].Id);

            _repositoryMock.Verify(
                r => r.GetAppointmentsForSpecialistAsync(2, date),
                Times.Once);
        }

        [TestMethod]
        public async Task GetAppointmentsForSpecialistAsync_UnknownSpecialist_ThrowsKeyNotFound()
        {
            var date = new DateOnly(2027, 1, 12);

            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(99))
                .ReturnsAsync((Specialist?)null);

            var exception = await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.GetAppointmentsForSpecialistAsync(99, date));

            Assert.AreEqual("De specialist bestaat niet.", exception.Message);

            _repositoryMock.Verify(
                r => r.GetAppointmentsForSpecialistAsync(
                    It.IsAny<int>(),
                    It.IsAny<DateOnly>()),
                Times.Never);
        }

        #endregion


        #region Appointment status tests

        [TestMethod]
        public async Task UpdateAppointmentStatus_UnknownAppointment_ThrowsKeyNotFound()
        {
            _repositoryMock
                .Setup(r => r.GetByIdWithReferralAsync(1))
                .ReturnsAsync((Appointment?)null);
            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(10))
                .ReturnsAsync(new Specialist { Id = 1, UserId = 10 });

            var dto = new AppointmentUpdateStatusRequestDTO
            {
                AppointmentId = 1,
                Status = AppointmentStatus.Voltooid
            };

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.UpdateAppointmentStatus(10, dto));

            _repositoryMock.Verify(
                r => r.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()),
                Times.Never);

            _repositoryMock.Verify(
                r => r.UpdateStatus(It.IsAny<Appointment>(), It.IsAny<AppointmentStatus>()),
                Times.Never);
        }

        [TestMethod]
        public async Task UpdateAppointmentStatus_UnknownSpecialist_ThrowsKeyNotFound()
        {
            _repositoryMock
                .Setup(r => r.GetByIdWithReferralAsync(1))
                .ReturnsAsync(new Appointment
                {
                    Id = 1,
                    Status = AppointmentStatus.Ingepland
                });
            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(99))
                .ReturnsAsync((Specialist?)null);

            var dto = new AppointmentUpdateStatusRequestDTO
            {
                AppointmentId = 1,
                Status = AppointmentStatus.Voltooid
            };

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.UpdateAppointmentStatus(99, dto));

            _repositoryMock.Verify(
                r => r.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()),
                Times.Never);

            _repositoryMock.Verify(
                r => r.UpdateStatus(It.IsAny<Appointment>(), It.IsAny<AppointmentStatus>()),
                Times.Never);
        }

        [TestMethod]
        public async Task UpdateAppointmentStatus_DifferentSpecialist_ThrowsUnauthorizedAccess()
        {
            _repositoryMock
                .Setup(r => r.GetByIdWithReferralAsync(1))
                .ReturnsAsync(new Appointment
                {
                    Id = 1,
                    Status = AppointmentStatus.Ingepland
                });
            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(10))
                .ReturnsAsync(new Specialist { Id = 2, UserId = 10 });

            var dto = new AppointmentUpdateStatusRequestDTO
            {
                AppointmentId = 1,
                Status = AppointmentStatus.Voltooid
            };

            var exception = await Assert.ThrowsAsync<UnauthorizedAccessException>(
                () => _sut.UpdateAppointmentStatus(10, dto));

            Assert.AreEqual("U mag deze afspraak niet aanpassen.", exception.Message);

            _repositoryMock.Verify(
                r => r.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()),
                Times.Never);

            _repositoryMock.Verify(
                r => r.UpdateStatus(It.IsAny<Appointment>(), It.IsAny<AppointmentStatus>()),
                Times.Never);
        }

        [TestMethod]
        [DataRow(AppointmentStatus.Voltooid)]
        [DataRow(AppointmentStatus.Geannuleerd)]
        [DataRow(AppointmentStatus.TeLaatGeannuleerd)]
        public async Task UpdateAppointmentStatus_TerminalStatus_ThrowsInvalidOperation(
    AppointmentStatus currentStatus)
        {
            var appointment = new Appointment
            {
                Id = 1,
                SpecialistId = 1,
                Status = currentStatus
            };

            _repositoryMock
                .Setup(r => r.GetByIdWithReferralAsync(1))
                .ReturnsAsync(appointment);
            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(10))
                .ReturnsAsync(new Specialist { Id = 1, UserId = 10 });

            var dto = new AppointmentUpdateStatusRequestDTO
            {
                AppointmentId = 1,
                Status = AppointmentStatus.Ingepland
            };

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => _sut.UpdateAppointmentStatus(10, dto));

            _repositoryMock.Verify(
                r => r.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()),
                Times.Never);

            _repositoryMock.Verify(
                r => r.UpdateStatus(It.IsAny<Appointment>(), It.IsAny<AppointmentStatus>()),
                Times.Never);
        }

        [TestMethod]
        public async Task UpdateAppointmentStatus_ValidStatus_UpdatesAppointment()
        {
            var appointment = new Appointment
            {
                Id = 1,
                SpecialistId = 1,
                Status = AppointmentStatus.Ingepland
            };

            _repositoryMock
                .Setup(r => r.GetByIdWithReferralAsync(1))
                .ReturnsAsync(appointment);
            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(10))
                .ReturnsAsync(new Specialist { Id = 1, UserId = 10 });

            _repositoryMock
                .Setup(r => r.UpdateStatus(appointment, AppointmentStatus.Geannuleerd))
                .ReturnsAsync(new Appointment
                {
                    Id = 1,
                    SpecialistId = 1,
                    Status = AppointmentStatus.Geannuleerd
                });

            var dto = new AppointmentUpdateStatusRequestDTO
            {
                AppointmentId = 1,
                Status = AppointmentStatus.Geannuleerd
            };

            await _sut.UpdateAppointmentStatus(10, dto);

            _repositoryMock.Verify(
                r => r.UpdateStatus(appointment, AppointmentStatus.Geannuleerd),
                Times.Once);

            _repositoryMock.Verify(
                r => r.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()),
                Times.Once);

            _claimServiceMock.Verify(
                c => c.AddClaimLineAsync(It.IsAny<int>()),
                Times.Never);
        }

        [TestMethod]
        public async Task UpdateAppointmentStatus_MarkAsCompleted_CreatesClaimLine()
        {
            var appointment = new Appointment
            {
                Id = 1,
                SpecialistId = 1,
                Status = AppointmentStatus.Ingepland
            };

            _repositoryMock
                .Setup(r => r.GetByIdWithReferralAsync(1))
                .ReturnsAsync(appointment);
            _planningRepositoryMock
                .Setup(r => r.GetSpecialistAsync(10))
                .ReturnsAsync(new Specialist { Id = 1, UserId = 10 });

            _repositoryMock
                .Setup(r => r.UpdateStatus(appointment, AppointmentStatus.Voltooid))
                .ReturnsAsync(new Appointment
                {
                    Id = 1,
                    SpecialistId = 1,
                    Status = AppointmentStatus.Voltooid
                });

            var dto = new AppointmentUpdateStatusRequestDTO
            {
                AppointmentId = 1,
                Status = AppointmentStatus.Voltooid
            };

            await _sut.UpdateAppointmentStatus(10, dto);

            _repositoryMock.Verify(
                r => r.UpdateStatus(appointment, AppointmentStatus.Voltooid),
                Times.Once);

            _claimServiceMock.Verify(
                c => c.AddClaimLineAsync(1),
                Times.Once);

            _repositoryMock.Verify(
                r => r.ExecuteInTransactionAsync(It.IsAny<Func<Task>>()),
                Times.Once);
        }

        #endregion
    }
}
