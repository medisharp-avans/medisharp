using System.Text.Json.Serialization;

namespace Server.Models.Enums.Claims
{
    /// <summary>Why a claim may not be sent to the insurer (see ClaimSubmissionRules).</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<ClaimSubmitBlock>))]
    public enum ClaimSubmitBlock
    {
        /// <summary>The claim is already in a batch.</summary>
        AlreadySubmitted,

        /// <summary>The claim does not have the status ReadyToSend.</summary>
        NotReadyToSend,

        /// <summary>The claim has no claim lines.</summary>
        NoTreatments,

        /// <summary>A claim line belongs to an appointment without a treatment code.</summary>
        TreatmentWithoutCode
    }
}
