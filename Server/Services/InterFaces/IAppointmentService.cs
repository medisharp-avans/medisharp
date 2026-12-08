
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;

namespace Server.Services.InterFaces
{
    /// <summary>
    /// Defines business logic operations related to managing appointments.
    /// </summary>
    public interface IAppointmentService
    {
        /// <summary>
        /// Retrieves all appointments belonging to the specialist associated with the specified user on a given date.
        /// </summary>
        /// <param name="userId">The ID of the authenticated user.</param>
        /// <param name="date">The date on which the appointments must start.</param>
        /// <returns>A list of the specialist's appointments on the specified date.</returns>
        /// <exception cref="KeyNotFoundException">Thrown when the user is not associated with a specialist.</exception>
        Task<List<Appointment>> GetAppointmentsForSpecialistAsync(int userId, DateOnly date);

        /// <summary>
        /// Creates an appointment automatically by finding an available specialist and time slot.
        /// </summary>
        /// <param name="appointment">The request containing the patient, appointment and referral details.</param>
        /// <returns>The newly created <see cref="Appointment"/> entity.</returns>
        Task<Appointment> CreateAutomaticAppointment(AppointmentAutomaticRequestDTO appointment);

        /// <summary>
        /// Retrieves the specialist associated with the specified user.
        /// </summary>
        /// <param name="userId">The ID of the user whose specialist record should be retrieved.</param>
        /// <returns>The associated <see cref="Specialist"/> entity, or <see langword="null"/> if no specialist exists.</returns>
        Task<Specialist?> GetSpecialistByUserIdAsync(int userId);

        /// <summary>
        /// Creates an appointment manually for a specific specialist and creates its associated referral.
        /// </summary>
        /// <param name="dto">The request containing the patient, specialist, appointment time and referral details.</param>
        /// <returns>The newly created <see cref="Appointment"/> entity.</returns>
        Task<Appointment> CreateManualAppointment(CreateAppointmentWithReferralRequestDTO dto);

        /// <summary>
        /// Updates the status of an existing appointment.
        /// </summary>
        /// <param name="dto">The request containing the appointment ID and the new status.</param>
        /// <exception cref="KeyNotFoundException">Thrown when the specified appointment does not exist.</exception>
        /// <exception cref="InvalidOperationException">Thrown when the requested status change is not allowed.</exception>
        /// <exception cref="AppointmentAlreadyClaimedException">Thrown when the appointment has already been claimed.</exception>
        Task UpdateAppointmentStatus(AppointmentUpdateStatusRequestDTO dto);
    }
}
