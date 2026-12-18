using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Claims
{
    /// <summary>The claims the administration selected to submit to the insurer as one batch (DEC-01).</summary>
    public class SubmitClaimBatchRequestDTO
    {
        [Required]
        [MinLength(1, ErrorMessage = "Selecteer minstens één declaratie om in te dienen.")]
        public List<int> ClaimIds { get; set; } = [];
    }
}
