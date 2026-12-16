using Server.Models.Enums.Claims;

namespace Server.Models.Claims
{
    /// <summary>
    /// The one place that decides whether a claim may be sent to the insurer (AC-DEC-01_5).
    /// ClaimService enforces it when a batch is submitted, and the claims overview sends it along,
    /// so the client only shows the outcome and never applies the rule itself.
    /// </summary>
    public static class ClaimSubmissionRules
    {
        /// <summary>The most claims one batch may hold, as agreed with the client (DEC-01).</summary>
        public const int MaxClaimsPerBatch = 10;

        /// <summary>The message for a selection that is too big (Dutch, it ends up in the client).</summary>
        public static string TooManyClaimsMessage(int count) =>
            $"Een batch mag maximaal {MaxClaimsPerBatch} declaraties bevatten; er zijn er {count} geselecteerd.";

        /// <summary>Returns why the claim may not be submitted, or null when it may.</summary>
        public static ClaimSubmitBlock? BlockOf(bool isSubmitted, ClaimStatus status, int lineCount, bool hasTreatmentWithoutCode)
        {
            if (isSubmitted) return ClaimSubmitBlock.AlreadySubmitted;
            if (status != ClaimStatus.ReadyToSend) return ClaimSubmitBlock.NotReadyToSend;
            if (lineCount == 0) return ClaimSubmitBlock.NoTreatments;
            if (hasTreatmentWithoutCode) return ClaimSubmitBlock.TreatmentWithoutCode;
            return null;
        }

        /// <summary>The message for the user (Dutch, it ends up in the client).</summary>
        public static string MessageFor(int claimId, ClaimSubmitBlock block) => block switch
        {
            ClaimSubmitBlock.AlreadySubmitted => $"Declaratie {claimId} is al ingediend.",
            ClaimSubmitBlock.NotReadyToSend => $"Declaratie {claimId} is nog niet klaar om te versturen.",
            ClaimSubmitBlock.NoTreatments => $"Declaratie {claimId} heeft geen behandelingen.",
            ClaimSubmitBlock.TreatmentWithoutCode => $"Declaratie {claimId} heeft een behandeling zonder behandelcode.",
            _ => throw new ArgumentOutOfRangeException(nameof(block), block, "Unknown submit block.")
        };
    }
}
