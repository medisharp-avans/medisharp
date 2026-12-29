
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
        public DateTime LastModifiedAt { get; set; } = DateTime.UtcNow;

        public ICollection<ClaimLine> ClaimLines { get; set; } = new List<ClaimLine>();

        /// <summary>
        /// One sentence about what the insurer did with the lines, for example "2 van 3 behandelingen volledig vergoed,
        /// 1 afgewezen" (Dutch, it ends up in the client). Null while no line has an answer.
        /// </summary>
        public static string? SummarizeOutcome(IReadOnlyCollection<ClaimLineStatus> lineStatuses)
        {
            var total = lineStatuses.Count;
            var pending = lineStatuses.Count(s => s == ClaimLineStatus.Pending);
            if (total == 0 || pending == total) return null;

            var parts = new List<string>
            {
                $"{lineStatuses.Count(s => s == ClaimLineStatus.Reimbursed)} van {total} {(total == 1 ? "behandeling" : "behandelingen")} volledig vergoed"
            };

            var partial = lineStatuses.Count(s => s == ClaimLineStatus.PartiallyReimbursed);
            var rejected = lineStatuses.Count(s => s == ClaimLineStatus.Rejected);
            if (partial > 0) parts.Add($"{partial} gedeeltelijk vergoed");
            if (rejected > 0) parts.Add($"{rejected} afgewezen");
            if (pending > 0) parts.Add($"{pending} in afwachting");

            return string.Join(", ", parts);
        }
    }
}
