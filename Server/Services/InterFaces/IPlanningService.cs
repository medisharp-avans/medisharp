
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
        Task<SpecialistAppointmentDTO> SetSpecialistForAppointment(AppointmentManualRequestDTO dto);

        /// <summary>
        /// Retrieves the specialist associated with the specified user.
        /// </summary>
        /// <param name="userId">The ID of the user whose specialist record should be retrieved.</param>
        /// <returns>The associated <see cref="Specialist"/> entity, or <see langword="null"/> if no specialist exists.</returns>
        Task<Specialist?> GetSpecialismByUserId(int userId);
    }
}
