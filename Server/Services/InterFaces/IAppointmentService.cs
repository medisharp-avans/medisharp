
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
        /// Plans the first free appointment for an already saved referral (from tomorrow, Monday to Friday,
        /// 09:00-17:00, within three weeks) and links it to that referral.
        /// </summary>
        /// <param name="referral">The saved referral to plan an appointment for.</param>
        /// <param name="cancellationToken">Cancels the save.</param>
        /// <returns>The planned <see cref="Appointment"/>, or <see langword="null"/> when no slot is free; the referral then stays open.</returns>
        Task<Appointment?> ScheduleReferralAsync(Referral referral, CancellationToken cancellationToken = default);
    }
}
