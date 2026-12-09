using Server.Models;
using Server.Models.DTO;
using Server.Models.DTO.Requests;

namespace Server.Repositories.InterFaces
{
    public interface IAppointmentRepository : IRepository<Appointment>
    {
        /// <summary>
        /// Creates a new appointment for an existing referral specified by <paramref name="dto"/>.ReferralId.
        /// </summary>
        /// <param name="dto">The data transfer object containing appointment creation details.</param>
        /// <returns>The newly created <see cref="Appointment"/> entity.</returns>
        /// <exception cref="Server.Exceptions.SlotUnavailableException">Thrown when the time overlaps another active appointment of the specialist.</exception>
        Task<Appointment> CreateAsync(CreateAppointmentDTO dto);

        /// <summary>
        /// Creates both a referral (with the status "Ingepland") and the appointment in a single atomic database transaction, ensuring all-or-nothing execution.
        /// Note that any provided ReferralId within the appointment DTO will be ignored.
        /// </summary>
        /// <param name="appointment">The appointment details to create.</param>
        /// <param name="referral">The referral details to create alongside the appointment.</param>
        /// <returns>The newly created <see cref="Appointment"/> entity.</returns>
        /// <exception cref="Server.Exceptions.SlotUnavailableException">Thrown when the time overlaps another active appointment of the specialist, also when that appointment was booked at the same moment.</exception>
        Task<Appointment> CreateWithReferralAsync(CreateAppointmentDTO appointment, CreateReferralRequestDTO referral);

        /// <summary>
        /// Creates the appointment for an already saved referral and sets the referral's status to "Ingepland"
        /// in the same save, so both change together or not at all.
        /// </summary>
        /// <param name="referral">The saved (tracked) referral the appointment belongs to.</param>
        /// <param name="slot">The specialist and time slot found by the planner.</param>
        /// <param name="cancellationToken">Cancels the save.</param>
        /// <returns>The newly created <see cref="Appointment"/> entity.</returns>
        /// <exception cref="Server.Exceptions.SlotUnavailableException">Thrown when the time overlaps another active appointment of the specialist, also when that appointment was booked at the same moment.</exception>
        Task<Appointment> CreateForReferralAsync(Referral referral, SpecialistAppointmentDTO slot,
            CancellationToken cancellationToken = default);
    }
}
