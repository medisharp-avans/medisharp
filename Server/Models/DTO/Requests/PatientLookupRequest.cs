using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Server.Models.DTO.Requests;

/// <summary>Looks up patients by the start of their recorded surname.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record PatientLookupRequest(
    [Required(ErrorMessage = "Vul de achternaam in"), StringLength(200)] string LastName,
    [Range(0, int.MaxValue)] int Offset = 0)
{
    public const int PageSize = 10;
}
