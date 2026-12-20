namespace Server.Models
{
    public class CallNotice
    {
        public int Id { get; set; }
        public int AppointmentId { get; set; }
        public Appointment Appointment { get; set; } = null!;
        public DateTime OriginalStartTime { get; set; }
    }
}
