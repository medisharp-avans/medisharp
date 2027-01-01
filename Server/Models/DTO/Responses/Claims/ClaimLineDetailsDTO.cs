using System.Text.Json.Serialization;
using Server.Models.Enums.Claims;

namespace Server.Models.DTO.Responses.Claims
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
        /// <summary>The reason of the insurer in plain Dutch; filled in by ClaimService.</summary>
        public string? RejectionReason { get; init; }

        /// <summary>The reason as stored. Only used by ClaimService to build the text and the flags; not sent to the client.</summary>
        [JsonIgnore]
        public RejectionReason? RejectionReasonCode { get; init; }

        /// <summary>True when this line is sent again after the policy number is corrected. Decided by the server.</summary>
        public bool CanBeCorrected { get; init; }
        public bool CanPreparePatientInvoice { get; init; }

        [JsonIgnore]
        public bool HasPatientInvoice { get; init; }

        public int SubmissionCount { get; init; }
        public DateTime? SubmittedAt { get; init; }
    }
}
