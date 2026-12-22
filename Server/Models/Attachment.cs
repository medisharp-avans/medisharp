
namespace Server.Models
{
    /// <summary>
    /// Metadata for an optional referral attachment. File content is stored separately.
    /// </summary>
    public class Attachment
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public int? ReferralId { get; set; }
        public Referral? Referral { get; set; }
        public int? ResearchResultId { get; set; }
        public ResearchResult? ResearchResult { get; set; }

        public int UploadedById { get; set; }
        public User UploadedBy { get; set; } = null!;
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

        public required string FileName { get; set; }
        public required string ContentType { get; set; }

        /// <summary>Internal file identifier assigned by the upload service.</summary>
        public required string StorageKey { get; set; }
        public long SizeInBytes { get; set; }
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    }
}
