using System.Text.Json.Serialization;

namespace Server.Models.Enums.Claims
{
    /// <summary>
    /// Why the insurer did not reimburse a claim line in full (column claim_lines.rejection_reason).
    /// The JSON names are the values of "reden" in the insurer API.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<RejectionReason>))]
    public enum RejectionReason
    {
        /// <summary>The policy does not cover (all of) the treatment.</summary>
        [JsonStringEnumMemberName("polisvoorwaarde")]
        PolicyCondition,

        /// <summary>The maximum reimbursement of the policy is reached.</summary>
        [JsonStringEnumMemberName("maximum bereikt")]
        MaximumReached,

        /// <summary>The insurer does not know the policy number.</summary>
        [JsonStringEnumMemberName("polisnummer ongeldig")]
        InvalidPolicyNumber,

        /// <summary>The insurer refused the request itself (400). Not a value of the API; set by MediSharp.</summary>
        InvalidRequest
    }
}
