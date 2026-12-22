namespace Server.Models.DTO.Responses.GeneralPractitionerPortal;

/// <summary>Only patient fields needed for the referral form.</summary>
public record ReferralPatientDTO(
    string Bsn, string PatientFirstName, string? PatientNamePrefix, string PatientLastName,
    string PatientPostalCode, string PatientHouseNumber,
    string? PatientPhoneNumber, string PatientEmailAddress);

/// <summary>Up to five matches and an indication that the search can be narrowed down.</summary>
public record ReferralPatientSearchDTO(IReadOnlyList<ReferralPatientDTO> Patients, bool HasMore);
