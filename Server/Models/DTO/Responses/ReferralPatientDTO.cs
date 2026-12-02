namespace Server.Models.DTO.Responses;

/// <summary>Only patient fields needed for the referral form.</summary>
public record ReferralPatientDTO(
    string Bsn, string PatientFirstName, string? PatientNamePrefix, string PatientLastName,
    string PatientPostalCode, string PatientHouseNumber,
    string? PatientPhoneNumber, string PatientEmailAddress);
