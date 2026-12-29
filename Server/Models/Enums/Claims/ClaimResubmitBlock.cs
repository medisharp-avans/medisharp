
namespace Server.Models.Enums.Claims
{
    /// <summary>Why a claim may not be sent to the insurer again (see ClaimResubmissionRules).</summary>
    public enum ClaimResubmitBlock
    {
        /// <summary>The insurer has not answered all lines yet, or the claim is handled by hand.</summary>
        NotProcessed,

        /// <summary>No line was rejected because of the policy number, or it was already sent again.</summary>
        NothingToCorrect
    }
}
