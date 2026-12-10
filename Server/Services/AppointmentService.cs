
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;

namespace Server.Services
{
    /// <summary>
    /// Provides business logic for creating appointments and retrieving specialist information.
    /// </summary>
    /// <param name="repository">The repository used to create appointments and referrals.</param>
    /// <param name="planningService">The service responsible for finding an available specialist and time slot.</param>
    /// <param name="planningRepository">The repository used to retrieve patients and check specialist availability.</param>
    /// <param name="calculateService">The service used to calculate appointment end times.</param>
    public class AppointmentService(
        IAppointmentRepository repository,
        IPlanningService planningService,
        IPlanningRepository planningRepository,
        ICalculateService calculateService) : IAppointmentService
    {
        private const int MaxScheduleAttempts = 3;

        /// <inheritdoc />
        public Task<OverdueReferralAppointmentsPageDTO> GetOverdueReferralAppointmentsAsync(int page,
            CancellationToken cancellationToken) => repository.GetOverdueReferralAppointmentsAsync(page, cancellationToken);

        /// <inheritdoc />
        /// <exception cref="KeyNotFoundException">Thrown when the specified patient does not exist in the database.</exception>
        /// <exception cref="SlotUnavailableException">Thrown when no suitable specialist or available time slot can be found.</exception>
        public async Task<Appointment> CreateAutomaticAppointment(AppointmentAutomaticRequestDTO dto)
        {
            var newDto = await planningService.SetSpecialistForAppointment(dto);
            var patient = await planningRepository.GetByIdAsync(dto.PatientId) 
                ?? throw new KeyNotFoundException("De patiënt bestaat niet.");

            return await repository.CreateWithReferralAsync(
                new CreateAppointmentDTO
                {
                    PatientId = dto.PatientId,
                    SpecialistId = newDto.SpecialistId,
                    StartTime = newDto.StartTime,
                    EndTime = newDto.EndTime,
                    IsAutoScheduled = true
                },
                new CreateReferralRequestDTO
                {
                    PatientId = dto.PatientId,
                    GeneralPractitionerId = patient.GeneralPractitionerId!.Value,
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
            var patient = await planningRepository.GetByIdAsync(dto.PatientId) 
                ?? throw new KeyNotFoundException("De patiënt bestaat niet.");

            DateTime startTime = DateTime.SpecifyKind(
                dto.StartTime,
                DateTimeKind.Unspecified);

            var endtime = await calculateService.CalculateAppointmentEndTime(startTime, dto.TreatmentCode);

            bool isAvailable = await planningService.IsSlotAvailableAsync(
                dto.SpecialistId!.Value,
                startTime,
                endtime);

            if (!isAvailable)
                throw new SlotUnavailableException(
                    "Er is geen beschikbaar tijdslot voor u gevonden op het gegeven tijdstip");

            return await repository.CreateWithReferralAsync(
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
                    GeneralPractitionerId = patient.GeneralPractitionerId!.Value,
                    Specialism = dto.Specialism!.Value,
                    PreferredSpecialistId = dto.SpecialistId,
                    Reason = dto.Reason,
                    Questionnaire = dto.Questionnaire,
                    Urgency = dto.Urgency,
                    TreatmentCode = dto.TreatmentCode
                });
        }

        /// <inheritdoc />
        public async Task<Appointment?> ScheduleReferralAsync(Referral referral,
            CancellationToken cancellationToken = default)
        {
            // Another request can take the same slot between finding and saving it; then look again.
            for (var attempt = 1; ; attempt++)
            {
                SpecialistAppointmentDTO? slot;
                try
                {
                    slot = await planningService.FindSlotForReferralAsync(referral, cancellationToken);
                }
                catch (ExternalCalendarUnavailableException)
                {
                    await repository.RecordExternalCalendarUnavailableAsync(referral.Id, cancellationToken);
                    return null;
                }
                if (slot is null) return null;

                try
                {
                    return await repository.CreateForReferralAsync(referral, slot, cancellationToken);
                }
                catch (SlotUnavailableException) when (attempt < MaxScheduleAttempts)
                {
                }
                catch (SlotUnavailableException)
                {
                    return null;
                }
            }
        }

        /// <inheritdoc />
        public async Task<Specialist?> GetSpecialistByUserIdAsync(int userId)
        {
            return await planningRepository.GetSpecialistAsync(userId);
        }
    }
}
