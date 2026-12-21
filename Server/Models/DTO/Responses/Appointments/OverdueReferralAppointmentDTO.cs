using System.Text.Json.Serialization;

namespace Server.Models.DTO.Responses.Appointments;

/// <summary>Appointment information needed by the administration to identify a late referral.</summary>
public record OverdueReferralAppointmentDTO(
    int ReferralId,
    string PatientName,
    [property: JsonConverter(typeof(JsonStringEnumConverter<Specialism>))] Specialism Specialism,
    DateTime StartTime);
