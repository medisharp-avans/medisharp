using System.Text.Json.Serialization;

namespace Server.Models.DTO.Responses.Claims
{
    /// <summary>
    /// One row of the claims overview (GET /api/claims). A DTO, because the Claim entity points to the
    /// patient and the claim lines, and we only want to send what the overview shows.
    /// Init properties instead of a constructor, so EF Core can still filter and sort after the projection.
    /// </summary>
    public record ClaimOverviewDTO
    {
        public int Id { get; init; }
        public int PatientId { get; init; }
        public string PatientName { get; init; } = string.Empty;
        public string PolicyNumber { get; init; } = string.Empty;
        public ClaimStatus Status { get; init; }
        public int LineCount { get; init; }
        public decimal TotalAmount { get; init; }

        /// <summary>
        /// What the insurer's answers say about the claim, or null while it is not processed. Worked out in the
        /// query from the claim lines, so the overview can filter on it without opening every claim.
        /// </summary>
        public ClaimOutcome? Outcome { get; init; }

        /// <summary>Full name of the administration employee who reviewed the claim; null while it is not reviewed.</summary>
        public string? ReviewedByName { get; init; }

        public DateTime CreatedAt { get; init; }
        public DateTime? SubmittedAt { get; init; }
        public DateTime LastModifiedAt { get; init; }

        /// <summary>In a batch already; only used to work out SubmitBlock.</summary>
        [JsonIgnore]
        public bool IsSubmitted { get; init; }

        /// <summary>A line belongs to an appointment without a treatment code; only used to work out SubmitBlock.</summary>
        [JsonIgnore]
        public bool HasTreatmentWithoutCode { get; init; }

        /// <summary>
        /// Why the claim may not be sent to the insurer, or null when it may. The server decides this,
        /// so the client can disable the submit button and explain why without its own copy of the rule.
        /// </summary>
        public ClaimSubmitBlock? SubmitBlock =>
            ClaimSubmissionRules.BlockOf(IsSubmitted, Status, LineCount, HasTreatmentWithoutCode);
    }
}
