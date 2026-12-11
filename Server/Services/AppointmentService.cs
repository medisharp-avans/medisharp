using Microsoft.EntityFrameworkCore;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.Enums;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;
using Server.Utils;

namespace Server.Services
{
    /// <summary>
    /// Provides business logic for creating appointments and retrieving specialist information.
    /// </summary>
    /// <param name="repository">The repository used to create appointments and referrals.</param>
    /// <param name="planningService">The service responsible for finding an available specialist and time slot.</param>
    /// <param name="planningRepository">The repository used to retrieve patients and check specialist availability.</param>
    /// <param name="calculateService">The service used to calculate appointment end times.</param>
    /// <param name="claimService">The service used to administrate the claims flow</param>
    public class AppointmentService(
        IAppointmentRepository repository,
        IPlanningService planningService,
        IPlanningRepository planningRepository,
        ICalculateService calculateService,
        IClaimService claimService) : IAppointmentService
    {

        /// <inheritdoc />
        /// <exception cref="KeyNotFoundException">Thrown when the authenticated user is not associated with a specialist.</exception>
        public async Task<List<Appointment>> GetAppointmentsForSpecialistAsync(int userId, DateOnly date)
        {
            var specialist = await GetSpecialistByUserIdAsync(userId);

            if (specialist == null)
                throw new KeyNotFoundException("De specialist bestaat niet.");

            return await repository.GetAppointmentsForSpecialistAsync(specialist.Id, date);
        }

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
                    StartTime = ConvertDateTimeTo.UtcTime(newDto.StartTime),
                    EndTime = ConvertDateTimeTo.UtcTime(newDto.EndTime)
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
                    StartTime = ConvertDateTimeTo.UtcTime(startTime),
                    EndTime = ConvertDateTimeTo.UtcTime(endtime)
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
        public async Task<Specialist?> GetSpecialistByUserIdAsync(int userId)
        {
            return await planningRepository.GetSpecialistAsync(userId);
        }

        /// <inheritdoc />
        public async Task UpdateAppointmentStatus(AppointmentUpdateStatusRequestDTO dto)
        {
            var exiAppointment = await repository.GetByIdWithReferralAsync(dto.AppointmentId);

            if (exiAppointment == null)
                throw new KeyNotFoundException("De afspraak die u probeert aan te passen, bestaat niet");

            if (exiAppointment.Status == AppointmentStatus.Voltooid ||
                exiAppointment.Status == AppointmentStatus.Geannuleerd)
                throw new InvalidOperationException(message: "Het is niet toegestaan een Voltooide of geannuleerde status aan te passen.");

            await repository.ExecuteInTransactionAsync(async () =>
            {
                var appointment = await repository.UpdateStatus(exiAppointment, dto.Status);

                if (appointment.Status == AppointmentStatus.Voltooid)
                {
                    await claimService.AddClaimLineAsync(appointment.Id);
                }
            });
        }
    }
}
