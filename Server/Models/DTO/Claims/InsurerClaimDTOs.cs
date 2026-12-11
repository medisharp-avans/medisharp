using System.Text.Json.Serialization;
using Server.Models.Enums;
using Server.Models.Enums.Claims;

namespace Server.Models.DTO.Claims
{
    /// <summary>
    /// Body of POST /declaraties of the insurer API: one treatment of one patient. Holds no medical details
    /// (AC-DEC-01_4): only the policy number, the treatment code and the amount.
    /// </summary>
    public record InsurerClaimRequestDTO(
        [property: JsonPropertyName("polisnummer")] string PolicyNumber,
        [property: JsonPropertyName("behandelcode")] string TreatmentCode,
        [property: JsonPropertyName("bedrag")] decimal Amount);

    /// <summary>Answer of POST /declaraties: how much the insurer reimburses, and why when it is not everything.</summary>
    public record InsurerClaimResponseDTO(
        [property: JsonPropertyName("polisnummer")] string PolicyNumber,
        [property: JsonPropertyName("behandelcode")] string TreatmentCode,
        [property: JsonPropertyName("bedrag_ingediend")] decimal SubmittedAmount,
        [property: JsonPropertyName("bedrag_vergoed")] decimal ReimbursedAmount,
        [property: JsonPropertyName("reden")] RejectionReason? Reason);
}
