using Server.Models.Enums;

namespace Server.Models.DTO.Claims
{
    /// <summary>The data of an appointment that decides whether and how it can be claimed.</summary>
    public sealed record ClaimableAppointment(
        int Id,
        int PatientId,
        bool HasInsurance,
        string? EncryptedPolicyNumber,
        AppointmentStatus Status,
        decimal? Amount);
}
