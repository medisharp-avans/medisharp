using System.Text.Json.Serialization;

namespace Server.Models.Enums.Claims
{
    /// <summary>
    /// What the insurer's answers say about a claim as a whole. Not stored: worked out from the claim lines
    /// when the overview is read, so it can never disagree with the lines. Null while the claim is not processed.
    /// </summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ClaimOutcome>))]
    public enum ClaimOutcome
    {
        /// <summary>Every line was reimbursed in full.</summary>
        FullyReimbursed,

        /// <summary>Something was reimbursed, but not everything.</summary>
        PartiallyReimbursed,

        /// <summary>Nothing was reimbursed.</summary>
        Rejected,

        /// <summary>A line can still be corrected and sent again (DEC-02).</summary>
        ActionRequired
    }
}
