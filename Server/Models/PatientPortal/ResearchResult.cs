
namespace Server.Models.PatientPortal
{
    /// <summary>Result of an examination (table research_results).</summary>
    public class ResearchResult
    {
        public int Id { get; set; }
        public int EnteredById { get; set; }
        public User EnteredBy { get; set; } = null!;
        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;
        public ResearchResultStatus Status { get; set; }
        public string Type { get; set; } = string.Empty;
        public string? Note { get; set; }
        public string? Value { get; set; }
        public DateTime? ReleasedAt { get; set; }
        public ICollection<Attachment> Attachments { get; set; } = new List<Attachment>();
    }
}
