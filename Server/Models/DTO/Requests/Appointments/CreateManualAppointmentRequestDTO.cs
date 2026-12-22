using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Appointments;

public class CreateManualAppointmentRequestDTO
{
    [Range(1, int.MaxValue)]
    public int PatientId { get; set; }

    public DateTime StartTime { get; set; }

    [Required, StringLength(20)]
    public string TreatmentCode { get; set; } = string.Empty;
}
