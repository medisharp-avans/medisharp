using Server.Models.Enums;

/// <summary>
/// Represents an appointment response containing the appointment details.
/// </summary>
public record AppointmentResponseDTO(
    int Id,
    int PatientId,
    string? PatientFullName,
    int SpecialistId,
    int? ReferralId,
    DateTime StartTime,
    DateTime EndTime,
    AppointmentStatus Status);