using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Appointments
{
    /// <summary>Body of POST /api/appointments/{id}/reschedule.</summary>
    public class RescheduleAppointmentRequestDTO
    {
        /// <summary>The new start time, one of the slots of GET /api/appointments/{id}/available-slots (Dutch local time).</summary>
        [Required]
        public DateTime? StartTime { get; set; }
    }
}
