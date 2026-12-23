using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Server.Models.DTO.Requests.Users;

/// <summary>Looks up patients by the start of their first name, surname or full name.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record PatientLookupDTO(
    [Required(ErrorMessage = "Vul een naam in"), StringLength(200)] string Query);
