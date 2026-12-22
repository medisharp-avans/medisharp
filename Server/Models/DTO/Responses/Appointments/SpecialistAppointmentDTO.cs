namespace Server.Models.DTO.Responses.Appointments
{
    public class SpecialistAppointmentDTO
    {
        public int SpecialistId { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
    }
}
