using Server.Models.Enums.Claims_and_invoices;

namespace Server.Models.DTO.Responses
{
    public record ClaimLineDetailsDTO
    {
        public int id { get; init; }
        public string TreatmentDescription { get; init; } = string.Empty;
        public string TreatmentCode { get; init; } = string.Empty;
        public DateTime AppointmentStartTime { get; init; }
        public DateTime AppointmentEndTime { get; init; }
        public decimal SubmittedAmount { get; init; }
        public decimal? ReimbursedAmount { get; init; }
        public ClaimLineStatus Status { get; init; }
        public string? RejectionReason { get; init; }
        public int SubmissionCount { get; init; }
        public DateTime? SubmittedAt { get; init; }
    }
}
