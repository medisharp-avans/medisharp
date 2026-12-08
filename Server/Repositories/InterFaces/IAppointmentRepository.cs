using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.Enums;

namespace Server.Repositories.InterFaces
{
    public interface IAppointmentRepository : IRepository<Appointment>
    {
        /// <summary>
        /// Retrieves all appointments belonging to a specialist on the specified date.
        /// </summary>
        /// <param name="specialistId">The ID of the specialist whose appointments should be retrieved.</param>
        /// <param name="date">The date on which the appointments must start.</param>
        /// <returns>A list of appointments belonging to the specialist on the specified date, ordered by start time.</returns>
        Task<List<Appointment>> GetAppointmentsForSpecialistAsync(int specialistId, DateOnly date);

        /// <summary>
        /// Creates a new appointment for an existing referral specified by <paramref name="dto"/>.ReferralId.
        /// </summary>
        /// <param name="dto">The data transfer object containing appointment creation details.</param>
        /// <returns>The newly created <see cref="Appointment"/> entity.</returns>
        Task<Appointment> CreateAsync(CreateAppointmentDTO dto);

        /// <summary>
        /// Creates both a referral (with the status "Ingepland") and the appointment in a single atomic database transaction, ensuring all-or-nothing execution.
        /// Note that any provided ReferralId within the appointment DTO will be ignored.
        /// </summary>
        /// <param name="appointment">The appointment details to create.</param>
        /// <param name="referral">The referral details to create alongside the appointment.</param>
        /// <returns>The newly created <see cref="Appointment"/> entity.</returns>
        /// <exception cref="Server.Exceptions.SlotUnavailableException">Thrown when the requested time slot was just taken by another appointment.</exception>
        Task<Appointment> CreateWithReferralAsync(CreateAppointmentDTO appointment, CreateReferralRequestDTO referral);

        /// <summary>
        /// Retrieves an appointment by its ID, including its associated referral.
        /// </summary>
        /// <param name="id">The unique identifier of the appointment.</param>
        /// <returns>The appointment with its referral, or <see langword="null"/> if no appointment is found.</returns>
        Task<Appointment?> GetByIdWithReferralAsync(int id);

        /// <summary>
        /// Updates the status of an existing appointment.
        /// </summary>
        /// <param name="appointment">The appointment to update.</param>
        /// <param name="status">The new status to assign to the appointment.</param>
        /// <returns>The updated <see cref="Appointment"/> entity.</returns>
        /// <exception cref="KeyNotFoundException">Thrown when the specified appointment does not exist.</exception>
        Task<Appointment> UpdateStatus(Appointment appointment, AppointmentStatus status);
    }
}
