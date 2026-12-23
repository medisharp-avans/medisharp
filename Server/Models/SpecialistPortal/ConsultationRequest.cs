
namespace Server.Models.SpecialistPortal
{
    /// <summary>Request for a consultation by another specialist, ZKH-04 (table consultation_requests).</summary>
    public class ConsultationRequest
    {
        public int Id { get; set; }

        public int PatientId { get; set; }

        public Patient Patient { get; set; } = null!;

        public int RequesterId { get; set; }

        public Specialist Requester { get; set; } = null!;

        public Specialism RequestedSpecialism { get; set; }

        public int? RecipientId { get; set; }

        public Specialist? Recipient { get; set; }

        public ConsultationRequestStatus Status { get; set; } = ConsultationRequestStatus.Requested;

        public string Question { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
