using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests
{
    public record ConnectIcalRequestDTO(
        [Required]
        [StringLength(2048)]
        string IcalUrl
    );
}