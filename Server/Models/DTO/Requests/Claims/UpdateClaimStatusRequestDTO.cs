using Server.Models.Enums.Claims;
using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Claims
{
    public record UpdateClaimStatusRequestDTO
    {
        [Required]
        [EnumDataType(typeof(ClaimStatus))]
        public ClaimStatus Status { get; init; }
    }
}
