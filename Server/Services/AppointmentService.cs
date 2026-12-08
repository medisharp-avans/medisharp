using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    /// <summary>
    /// Provides business logic for creating appointments and retrieving specialist information.
    /// </summary>
    public class AppointmentService : IAppointmentService
    {
        private readonly IAppointmentRepository _repository;
        private readonly IPlanningRepository _planningRepository;
        private readonly IPlanningService _planningService;
        private readonly ICalculateService _calculateService;
        private readonly IClaimService _claimService;

        /// <summary>
        /// Initializes a new instance of the <see cref="AppointmentService"/> class.
        /// </summary>
        /// <param name="repository">The repository used to create appointments and referrals.</param>
        /// <param name="planningService">The service responsible for finding an available specialist and time slot.</param>
        /// <param name="planningRepository">The repository used to retrieve patients and check specialist availability.</param>
        /// <param name="calculateService">The service used to calculate appointment end times.</param>
        /// <param name="claimsService">The service used to administrate the claims flow</param>
        public AppointmentService(
            IAppointmentRepository repository,
            IPlanningService planningService,
            IPlanningRepository planningRepository,
            ICalculateService calculateService,
            IClaimService claimsService)
        {
            _repository = repository;
            _planningService = planningService;
            _planningRepository = planningRepository;
            _calculateService = calculateService;
            _claimService = claimsService;
        }

        /// <inheritdoc />
        /// <exception cref="KeyNotFoundException">Thrown when the authenticated user is not associated with a specialist.</exception>
        public async Task<List<Appointment>> GetAppointmentsForSpecialistAsync(int userId, DateOnly date)
        {
            var specialist = await GetSpecialistByUserIdAsync(userId);

            if (specialist == null)
                throw new KeyNotFoundException("De specialist bestaat niet.");

            return await _repository.GetAppointmentsForSpecialistAsync(specialist.Id, date);
        }

        /// <inheritdoc />
        /// <exception cref="KeyNotFoundException">Thrown when the specified patient does not exist in the database.</exception>
        /// <exception cref="SlotUnavailableException">Thrown when no suitable specialist or available time slot can be found.</exception>
        public async Task<Appointment> CreateAutomaticAppointment(AppointmentManualRequestDTO dto)
        {
            var newDto = await _planningService.SetSpecialistForAppointment(dto);
            var patient = await _planningRepository.GetByIdAsync(dto.PatientId);

            if (patient == null)
                throw new KeyNotFoundException("De patiënt bestaat niet.");

            return await _repository.CreateWithReferralAsync(
                new CreateAppointmentDTO
                {
                    PatientId = dto.PatientId,
                    SpecialistId = newDto.SpecialistId,
                    StartTime = newDto.StartTime,
                    EndTime = newDto.EndTime
                },
                new CreateReferralRequestDTO
                {
                    PatientId = dto.PatientId,
                    GeneralPractitionerId = patient.GeneralPractitionerId ?? 0,
                    Specialism = dto.Specialism!.Value,
                    PreferredSpecialistId = dto.PreferredSpecialistId,
                    Reason = dto.Reason,
                    Questionnaire = dto.Questionnaire,
                    Urgency = dto.Urgency,
                    TreatmentCode = dto.TreatmentCode
                });
        }

        /// <inheritdoc />
        /// <exception cref="KeyNotFoundException">Thrown when the specified patient does not exist in the database.</exception>
        /// <exception cref="SlotUnavailableException">Thrown when the specialist is unavailable or the requested time slot is already occupied.</exception>
        public async Task<Appointment> CreateManualAppointment(CreateAppointmentWithReferralRequestDTO dto)
        {
            var patient = await _planningRepository.GetByIdAsync(dto.PatientId);

            if (patient == null)
                throw new KeyNotFoundException("De patiënt bestaat niet.");

            DateTime startTime = DateTime.SpecifyKind(
                dto.StartTime,
                DateTimeKind.Unspecified);

            var endtime = await _calculateService.CalculateAppointmentEndTime(startTime, dto.TreatmentCode);

            bool isAvailable = await _planningService.IsSlotAvailableAsync(
                dto.SpecialistId!.Value,
                startTime,
                endtime);

            if (!isAvailable)
                throw new SlotUnavailableException(
                    "Er is geen beschikbaar tijdslot voor u gevonden op het gegeven tijdstip");

            return await _repository.CreateWithReferralAsync(
                new CreateAppointmentDTO
                {
                    PatientId = dto.PatientId,
                    SpecialistId = dto.SpecialistId!.Value,
                    StartTime = startTime,
                    EndTime = endtime
                },
                new CreateReferralRequestDTO
                {
                    PatientId = dto.PatientId,
                    GeneralPractitionerId = patient.GeneralPractitionerId ?? 0,
                    Specialism = dto.Specialism!.Value,
                    PreferredSpecialistId = dto.SpecialistId,
                    Reason = dto.Reason,
                    Questionnaire = dto.Questionnaire,
                    Urgency = dto.Urgency,
                    TreatmentCode = dto.TreatmentCode
                });
        }

        /// <inheritdoc />
        public async Task<Specialist?> GetSpecialistByUserIdAsync(int userId)
        {
            return await _planningRepository.GetSpecialistAsync(userId);
        }

        /// <inheritdoc />
        public async Task UpdateAppointmentStatus(AppointmentUpdateStatusRequestDTO dto)
        {
            var exiAppointment = await _repository.GetByIdWithReferralAsync(dto.AppointmentId);

            if (exiAppointment == null)
                throw new KeyNotFoundException("De afspraak die u probeert aan te passen, bestaat niet");

            if (exiAppointment.Status == AppointmentStatus.Voltooid ||
                exiAppointment.Status == AppointmentStatus.Geannuleerd)
                throw new InvalidOperationException(message: "Het is niet toegestaan een Voltooide of geannuleerde status aan te passen.");

            await _repository.ExecuteInTransactionAsync(async () =>
            {
                var appointment = await _repository.UpdateStatus(exiAppointment, dto.Status);

                if (appointment.Status == AppointmentStatus.Voltooid)
                {
                    await _claimService.AddClaimLineAsync(appointment.Id);
                }
            });
        }
    }
}
