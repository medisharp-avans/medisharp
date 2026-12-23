using Server.Models.Enums;
using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Appointments
{
    public class AppointmentUpdateStatusRequestDTO
    {
        public int AppointmentId { get; set; }

        [Required]
        [EnumDataType(typeof(AppointmentStatus))]
        public AppointmentStatus Status { get; set; }
    }
}
