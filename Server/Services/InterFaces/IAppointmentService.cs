
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;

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
        Task<Appointment> CreateAutomaticAppointment(AppointmentManualRequestDTO appointment);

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
        /// Retrieves the appointments the user may see: a patient their own, a specialist their own,
        /// a hospital employee all of them. Each row says whether the user may cancel or reschedule it now.
        /// </summary>
        /// <param name="userId">The id of the logged-in user.</param>
        /// <param name="role">The role of the logged-in user.</param>
        /// <param name="from">Start of the period (Dutch local time); default 30 days ago.</param>
        /// <param name="to">End of the period (Dutch local time, exclusive); default 90 days from today.</param>
        /// <returns>The appointments in the period, sorted by start time.</returns>
        /// <exception cref="UnauthorizedAccessException">The role may not see appointments (huisarts, systeembeheerder).</exception>
        /// <exception cref="ArgumentException">The period ends before it starts or is longer than one year.</exception>
        Task<List<AppointmentOverviewItemDTO>> GetAppointmentsAsync(int userId, UserRole role, DateTime? from, DateTime? to);

        /// <summary>
        /// Cancels an appointment (AFS-04a). A hospital employee may cancel every appointment, a specialist and a patient only their own.
        /// Appointments that already started or are no longer planned cannot be cancelled.
        /// When a patient cancels less than 24 hours before the start, they have to confirm first;
        /// the appointment then becomes "TeLaatGeannuleerd" and the costs are invoiced to the patient.
        /// </summary>
        /// <param name="appointmentId">The appointment to cancel.</param>
        /// <param name="userId">The id of the logged-in user.</param>
        /// <param name="role">The role of the logged-in user.</param>
        /// <param name="confirmLateCancellation">The patient confirmed that a late cancellation costs them money.</param>
        /// <returns>The new status and whether an invoice was created.</returns>
        /// <exception cref="KeyNotFoundException">The appointment does not exist.</exception>
        /// <exception cref="UnauthorizedAccessException">The user may not cancel this appointment.</exception>
        /// <exception cref="Exceptions.AppointmentNotChangeableException">The appointment already started or is not planned any more.</exception>
        /// <exception cref="Exceptions.LateCancellationConfirmationRequiredException">A patient cancels within 24 hours without confirming.</exception>
        Task<CancelAppointmentResultDTO> CancelAppointmentAsync(int appointmentId, int userId, UserRole role, bool confirmLateCancellation);

        /// <summary>
        /// Retrieves the free time slots of the same specialist that an appointment can be moved to (AFS-04b):
        /// Monday to Friday 09:00–17:00 in steps of 15 minutes, with the same duration, after the current time,
        /// not overlapping other appointments or private calendar events of the specialist.
        /// </summary>
        /// <param name="appointmentId">The appointment to move.</param>
        /// <param name="userId">The id of the logged-in user.</param>
        /// <param name="role">The role of the logged-in user (hospital employee, or the specialist of the appointment).</param>
        /// <param name="from">First day to search; today when omitted or in the past.</param>
        /// <param name="days">Number of days to search (1 to 60).</param>
        /// <returns>The free slots, sorted by start time.</returns>
        /// <exception cref="KeyNotFoundException">The appointment does not exist.</exception>
        /// <exception cref="UnauthorizedAccessException">The user may not reschedule this appointment.</exception>
        /// <exception cref="Exceptions.AppointmentNotChangeableException">The appointment already started or is not planned any more.</exception>
        /// <exception cref="ArgumentException">The number of days is not between 1 and 60.</exception>
        Task<List<AvailableSlotDTO>> GetAvailableSlotsAsync(int appointmentId, int userId, UserRole role, DateOnly? from, int days);

        /// <summary>The free time slots in the planning window (from tomorrow until three weeks later).</summary>
        Task<List<AvailableSlotDTO>> GetAvailableSlotsAsync(int appointmentId, int userId, UserRole role);

        /// <summary>
        /// Moves an appointment to another free time slot of the same specialist (AFS-04b). The duration stays the same
        /// and the old time slot becomes free. When the new slot was taken in the meantime, the original appointment stays unchanged.
        /// </summary>
        /// <param name="appointmentId">The appointment to move.</param>
        /// <param name="userId">The id of the logged-in user.</param>
        /// <param name="role">The role of the logged-in user (hospital employee, or the specialist of the appointment).</param>
        /// <param name="newStart">The new start time (Dutch local time).</param>
        /// <returns>The new times of the appointment.</returns>
        /// <exception cref="KeyNotFoundException">The appointment does not exist.</exception>
        /// <exception cref="UnauthorizedAccessException">The user may not reschedule this appointment.</exception>
        /// <exception cref="Exceptions.AppointmentNotChangeableException">The appointment already started or is not planned any more.</exception>
        /// <exception cref="ArgumentException">The new time is not a bookable slot (past, weekend, outside working hours, not on a quarter).</exception>
        /// <exception cref="Exceptions.SlotUnavailableException">The new time slot is (just) taken.</exception>
        Task<RescheduleAppointmentResultDTO> RescheduleAppointmentAsync(int appointmentId, int userId, UserRole role, DateTime newStart);
    }
}
