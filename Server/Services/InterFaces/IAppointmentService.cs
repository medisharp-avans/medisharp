
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;

namespace Server.Services.InterFaces
{
    /// <summary>
    /// Defines business logic operations related to managing appointments.
    /// </summary>
    public interface IAppointmentService
    {
        /// <summary>Gets one page of appointments that need a scheduling target notice.</summary>
        Task<OverdueReferralAppointmentsPageDTO> GetOverdueReferralAppointmentsAsync(int page,
            CancellationToken cancellationToken);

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
        /// Plans an appointment for a saved referral and links it to that referral.
        /// Searches beyond three weeks when the target period is full.
        /// </summary>
        /// <param name="referral">The saved referral to plan an appointment for.</param>
        /// <param name="cancellationToken">Cancels the search and save.</param>
        /// <returns>The planned <see cref="Appointment"/>, or <see langword="null"/> if no appointment can be made.</returns>
        Task<Appointment?> ScheduleReferralAsync(Referral referral, CancellationToken cancellationToken = default);
    }
}
