using Server.Models.Enums;
using Server.Models.Enums.Claims;

namespace Server.Models.Claims
{
    /// <summary>A claim for one patient that is submitted to the insurer (table claims).</summary>
    public class Claim
    {
        public int Id { get; set; }

        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;

        public int? BatchId { get; set; }
        public ClaimBatch? Batch { get; set; }

        /// <summary>The administration employee who reviewed the claim, once reviewed.</summary>
        public int? ReviewedById { get; set; }
        public AdministrationEmployee? ReviewedBy { get; set; }

        public ClaimStatus Status { get; set; } = ClaimStatus.ToReview;

        /// <summary>Copied by the server from the patient when the claim is created.</summary>
        public string EncryptedPolicyNumber { get; set; } = string.Empty;

        // Claim
        /// <summary>Concurrency token: stops a line from being added to a claim that was reviewed in the meantime.</summary>
        public byte[] RowVersion { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? SubmittedAt { get; set; }
        public DateTime LastModifiedAt { get; set; } = DateTime.UtcNow;

        public ICollection<ClaimLine> ClaimLines { get; set; } = new List<ClaimLine>();
    }
}
