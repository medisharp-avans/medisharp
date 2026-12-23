using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.SpecialistPortal
{
    public record ConnectIcalRequestDTO(
        [Required]
        [StringLength(2048)]
        string IcalUrl
    );
}