namespace Server.Models
{
    /// <summary>An e-mail the system sent (table email_messages).</summary>
    public class EmailMessage
    {
        public int Id { get; set; }

        public int? AppointmentId { get; set; }

        public Appointment? Appointment { get; set; }

        public int? InvoiceId { get; set; }

        public Invoice? Invoice { get; set; }

        public string RecipientEmail { get; set; } = string.Empty;

        public string Subject { get; set; } = string.Empty;

        public EmailType Type { get; set; }

        public DateTime SentAt { get; set; } = DateTime.UtcNow;
    }
}
