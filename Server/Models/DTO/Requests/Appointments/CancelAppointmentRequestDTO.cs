namespace Server.Models.DTO.Requests.Appointments
{
    /// <summary>Body of POST /api/appointments/{id}/cancel.</summary>
    public class CancelAppointmentRequestDTO
    {
        /// <summary>
        /// The patient confirms that a cancellation within 24 hours costs them money (AC-AFS-04a_5).
        /// Ignored for on-time cancellations and for specialists and hospital employees.
        /// </summary>
        public bool ConfirmLateCancellation { get; set; }
    }
}
