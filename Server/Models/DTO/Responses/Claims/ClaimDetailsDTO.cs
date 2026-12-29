using Server.Models.Enums.Claims;

namespace Server.Models.DTO.Responses.Claims
{
    public record ClaimDetailsDTO
    {
        public int Id { get; init; }
        public string PatientName { get; init; } = string.Empty;
        public string PolicyNumber { get; init; } = string.Empty;
        public ClaimStatus Status { get; init; }
        public string? ReviewedByName { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? SubmittedAt { get; init; }
        public DateTime LastModifiedAt { get; init; }

        /// <summary>True when the claim may be corrected and sent to the insurer again (DEC-02). Decided by the server.</summary>
        /// <summary>What the insurer did with the lines in one sentence, or null while no line has an answer.</summary>
        public string? OutcomeSummary { get; init; }

        public bool CanResubmit { get; init; }

        /// <summary>True when the claim may be handled by hand (DEC-02). Decided by the server.</summary>
        public bool CanHandleManually { get; init; }

        public List<ClaimLineDetailsDTO> ClaimLines { get; init; } = [];
    }
}
