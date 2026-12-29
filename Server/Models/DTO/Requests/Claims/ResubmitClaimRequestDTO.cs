using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Claims
{
    /// <summary>The corrected policy number with which a rejected claim is sent to the insurer again (DEC-02).</summary>
    public record ResubmitClaimRequestDTO
    {
        // The message ends up in the client, so it is in Dutch.
        [Required(ErrorMessage = "Vul het verbeterde polisnummer in.")]
        [StringLength(100, MinimumLength = 1, ErrorMessage = "Het polisnummer mag maximaal 100 tekens bevatten.")]
        public string PolicyNumber { get; init; } = string.Empty;
    }
}
