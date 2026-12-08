using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;

namespace Server.Repositories.InterFaces
{
    public interface IAppointmentRepository : IRepository<Appointment>
    {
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
        /// Retrieves an appointment that is about to be changed (cancelled or rescheduled), including its referral and treatment code.
        /// The entity is tracked, so changes are saved with <see cref="SaveChangesAsync"/>.
        /// </summary>
        /// <param name="id">The id of the appointment.</param>
        /// <returns>The appointment, or <c>null</c> when it does not exist.</returns>
        Task<Appointment?> GetForChangeAsync(int id);

        /// <summary>Retrieves the patient id of a user account.</summary>
        /// <param name="userId">The id of the logged-in user.</param>
        /// <returns>The patient id, or <c>null</c> when the user is not a patient.</returns>
        Task<int?> GetPatientIdByUserIdAsync(int userId);

        /// <summary>
        /// Retrieves the appointments that start within [<paramref name="from"/>, <paramref name="to"/>), sorted by start time.
        /// Pass a patient or specialist id to only get their appointments; pass neither to get all of them (hospital employees).
        /// </summary>
        /// <param name="patientId">Only appointments of this patient, or <c>null</c>.</param>
        /// <param name="specialistId">Only appointments of this specialist, or <c>null</c>.</param>
        /// <param name="from">Start of the period (Dutch local time, inclusive).</param>
        /// <param name="to">End of the period (Dutch local time, exclusive).</param>
        /// <returns>The overview rows, without the Can… flags (the service fills those in).</returns>
        Task<List<AppointmentOverviewItemDTO>> GetOverviewAsync(int? patientId, int? specialistId, DateTime from, DateTime to);

        /// <summary>
        /// Saves the changes of the tracked appointments, such as a new status (AFS-04a) or new times (AFS-04b).
        /// When saving fails, nothing is saved and the half-done changes are forgotten, so the original appointment stays as it was.
        /// </summary>
        /// <exception cref="Server.Exceptions.SlotUnavailableException">The time slot was just taken by another appointment of the same specialist.</exception>
        Task SaveChangesAsync();

        /// <summary>
        /// Runs <paramref name="work"/> in one serializable transaction, so a check on busy times and the save that follows it
        /// cannot be mixed with another request that books an overlapping time (AFS-04b).
        /// When two requests block each other, one of them gets a <see cref="Server.Exceptions.SlotUnavailableException"/>.
        /// </summary>
        /// <typeparam name="T">The result of the work.</typeparam>
        /// <param name="work">The check and the save.</param>
        /// <returns>The result of <paramref name="work"/>, after the transaction is committed.</returns>
        /// <exception cref="Server.Exceptions.SlotUnavailableException">Another request booked an overlapping time at the same moment.</exception>
        Task<T> InSerializableTransactionAsync<T>(Func<Task<T>> work);
    }
}
