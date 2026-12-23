namespace Server.Models.Enums.Claims
{
    /// <summary>Lifecycle status of a claim (lookup table claim_statuses).</summary>
    public enum ClaimStatus
    {
        /// <summary>Created, waiting for an administration employee to review it.</summary>
        ToReview,

        /// <summary>Reviewed and ready to be sent in the next batch.</summary>
        ReadyToSend,

        /// <summary>Sent to the insurer in a batch, waiting for its answer (AC-DEC-01_6).</summary>
        Submitted,

        /// <summary>Handled by the insurer.</summary>
        Processed,

        /// <summary>Taken out of the automatic flow and handled by hand.</summary>
        HandledManually
    }
}
