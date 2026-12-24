namespace Server.Models.Appointments
{
    /// <summary>Note of a specialist on an appointment (table notes).</summary>
    public class Note
    {
        public int Id { get; set; }

        public int AppointmentId { get; set; }

        public Appointment Appointment { get; set; } = null!;

        public string Text { get; set; } = string.Empty;

        public bool IsVisibleToGp { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastModifiedAt { get; set; }
    }
}
