using Server.Models.Enums.Claims_and_invoices;

namespace Server.Models.DTO.Responses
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
        public List<ClaimLineDetailsDTO> ClaimLines { get; init; } = [];
    }
}
