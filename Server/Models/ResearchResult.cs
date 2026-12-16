using Server.Models.Enums;

namespace Server.Models
{
    public class ResearchResult
    {
        public int Id { get; set; }
        public int EnteredById { get; set; }
        public User EnteredBy { get; set; } = null!;
        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;
        public ResearchResultStatus Status { get; set; }
        public string Type { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public DateTime ReleasedAt { get; set; } = DateTime.UtcNow;
        public ICollection<Attachment>? Attachments { get; set; }
    }
}