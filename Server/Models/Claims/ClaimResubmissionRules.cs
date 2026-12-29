
namespace Server.Models.Claims
{
    /// <summary>
    /// The one place that decides whether a processed claim may be corrected and sent to the insurer again,
    /// or must be handled by hand (DEC-02). ClaimService enforces it and the claim details send the outcome along,
    /// so the client only shows the result and never applies the rule itself.
    /// </summary>
    public static class ClaimResubmissionRules
    {
        /// <summary>A line may be sent again once: the first submission is the only one that can be corrected (AC-DEC-02_3).</summary>
        public const int MaxSubmissionsPerLine = 1;

        /// <summary>
        /// A line can be corrected when the insurer rejected it (in full or in part) because of the policy number
        /// and it was not sent again before. Other reasons (maximum reached, policy condition) cannot be fixed by the employee.
        /// </summary>
        public static bool IsCorrectable(ClaimLineStatus status, RejectionReason? reason, int submissionCount) =>
            status is ClaimLineStatus.Rejected or ClaimLineStatus.PartiallyReimbursed
            && reason == RejectionReason.InvalidPolicyNumber
            && submissionCount <= MaxSubmissionsPerLine;

        /// <summary>A line the insurer did not reimburse in full.</summary>
        public static bool IsNotFullyReimbursed(ClaimLineStatus status) =>
            status is ClaimLineStatus.Rejected or ClaimLineStatus.PartiallyReimbursed;

        /// <summary>Returns why the claim may not be sent again, or null when it may.</summary>
        public static ClaimResubmitBlock? BlockOf(ClaimStatus status, bool hasCorrectableLine)
        {
            if (status != ClaimStatus.Processed) return ClaimResubmitBlock.NotProcessed;
            if (!hasCorrectableLine) return ClaimResubmitBlock.NothingToCorrect;
            return null;
        }

        /// <summary>Whether the claim may be handled by hand: the insurer answered and not everything was reimbursed.</summary>
        public static bool CanHandleManually(ClaimStatus status, bool hasNotFullyReimbursedLine) =>
            status == ClaimStatus.Processed && hasNotFullyReimbursedLine;

        /// <summary>The message for the user (Dutch, it ends up in the client).</summary>
        public static string MessageFor(int claimId, ClaimResubmitBlock block) => block switch
        {
            ClaimResubmitBlock.NotProcessed => $"Declaratie {claimId} is nog niet verwerkt door de zorgverzekeraar.",
            ClaimResubmitBlock.NothingToCorrect => $"Declaratie {claimId} kan niet opnieuw worden ingediend. Handel de declaratie handmatig af.",
            _ => throw new ArgumentOutOfRangeException(nameof(block), block, "Unknown resubmit block.")
        };

        /// <summary>The reason of the insurer in plain Dutch (AC-DEC-02_1). Null when there is no reason.</summary>
        public static string? ReasonText(RejectionReason? reason) => reason switch
        {
            null => null,
            RejectionReason.PolicyCondition => "De polisvoorwaarden van de patiënt dekken deze behandeling niet (volledig).",
            RejectionReason.MaximumReached => "Het maximale vergoedingsbedrag van de polis is bereikt.",
            RejectionReason.InvalidPolicyNumber => "Het polisnummer is ongeldig of onbekend bij de zorgverzekeraar.",
            RejectionReason.InvalidRequest => "De zorgverzekeraar kon de aanvraag niet verwerken.",
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown rejection reason.")
        };
    }
}
