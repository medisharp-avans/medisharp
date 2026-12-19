using Server.Models.Enums;
using System.Text.Json.Serialization;

namespace Server.Models.DTO.Responses
{
    public record ReferralListItemDTO(int Id, string PatientName,
        [property: JsonConverter(typeof(JsonStringEnumConverter<Specialism>))] Specialism Specialism,
        string Urgency, string Status, string TreatmentCode, string Bsn,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? SchedulingIssue = null);

    public record TreatmentCodeDTO(string Code, string Description, int DurationInQuarters);
}
