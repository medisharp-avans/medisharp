
using Server.Models;
using Server.Models.DTO;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;

namespace Server.Services.InterFaces
{
    /// <summary>
    /// Defines business logic operations for planning appointments,
    /// retrieving patients and specialists, and assigning specialists to appointments.
    /// </summary>
    public interface IPlanningService
    {
        /// <summary>
        /// Retrieves all patients formatted for appointment planning.
        /// </summary>
        /// <returns>A list of <see cref="PlanningResponseDTO"/> containing patient planning details.</returns>
        Task<List<PlanningResponseDTO>> GetPatientsAsync();

        /// <summary>
        /// Retrieves treatment codes associated with a specific medical specialism.
        /// </summary>
        /// <param name="spec">The name or identifier of the medical specialism.</param>
        /// <returns>A list of matching <see cref="TreatmentCode"/> entities.</returns>
        Task<List<TreatmentCode>> GetCodesBySpecialist(string spec);

        /// <summary>
        /// Retrieves specialists associated with a specific medical specialism.
        /// </summary>
        /// <param name="spec">The name or identifier of the medical specialism.</param>
        /// <returns>A list of <see cref="PlanningResponseDTO"/> representing the specialists.</returns>
        Task<List<PlanningResponseDTO>> GetSpecialistsBySpecialism(string spec);

        /// <summary>
        /// Finds an available specialist and time slot for an appointment.
        /// A preferred specialist is evaluated first, followed by other specialists
        /// within the requested medical specialism.
        /// </summary>
        /// <param name="dto">The request containing the patient, treatment code, specialism and preferred specialist.</param>
        /// <returns>A <see cref="SpecialistAppointmentDTO"/> containing the selected specialist and appointment time.</returns>
        /// <exception cref="KeyNotFoundException">Thrown when the specified treatment code does not exist.</exception>
        /// <exception cref="Exceptions.SlotUnavailableException">Thrown when no suitable specialist or available time slot is found within the three-week search window.</exception>
        Task<SpecialistAppointmentDTO> SetSpecialistForAppointment(AppointmentAutomaticRequestDTO dto);

        /// <summary>
        /// Retrieves the specialist associated with the specified user.
        /// </summary>
        /// <param name="userId">The ID of the user whose specialist record should be retrieved.</param>
        /// <returns>The associated <see cref="Specialist"/> entity, or <see langword="null"/> if no specialist exists.</returns>
        Task<Specialist?> GetSpecialismByUserId(int userId);

        /// <summary>
        /// Checks whether a requested appointment time is valid and available for a specialist.
        /// </summary>
        /// <param name="specialistId">The ID of the specialist.</param>
        /// <param name="startTime">The requested appointment start time in Dutch local time.</param>
        /// <param name="endTime">The requested appointment end time in Dutch local time.</param>
        /// <returns><c>true</c> if the complete appointment fits within the planning rules and no conflicts exist; otherwise, <c>false</c>.</returns>
        Task<bool> IsSlotAvailableAsync(int specialistId, DateTime startTime, DateTime endTime);

        /// <summary>
        /// Retrieves unavailable appointment and calendar intervals within a specified time range.
        /// </summary>
        /// <param name="specialistId">The ID of the specialist.</param>
        /// <param name="startTime">The start time of the time range to check.</param>
        /// <param name="endTime">The end time of the time range to check.</param>
        /// <returns>Unavailable intervals without private calendar details.</returns>
        Task<List<SpecialistScheduleResponseDTO>> GetSpecialistScheduleAsync(
            int specialistId,
            DateTime startTime,
            DateTime endTime);

        /// <summary>
        /// Explains why a requested appointment time cannot be planned for a specialist, in Dutch for the user.
        /// </summary>
        /// <param name="specialistId">The ID of the specialist.</param>
        /// <param name="startTime">The requested appointment start time in Dutch local time.</param>
        /// <param name="endTime">The requested appointment end time in Dutch local time.</param>
        /// <returns>The reason, or <see langword="null"/> when the time can be planned.</returns>
        Task<string?> GetSlotUnavailableReasonAsync(int specialistId, DateTime startTime, DateTime endTime);
    }
}