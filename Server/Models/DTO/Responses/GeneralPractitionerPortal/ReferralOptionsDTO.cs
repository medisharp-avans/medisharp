namespace Server.Models.DTO.Responses.GeneralPractitionerPortal;

/// <summary>Medication and allergy choices supported by the referral form.</summary>
public record ReferralOptionsDTO(IReadOnlyList<string> Medication, IReadOnlyList<string> Allergies);
