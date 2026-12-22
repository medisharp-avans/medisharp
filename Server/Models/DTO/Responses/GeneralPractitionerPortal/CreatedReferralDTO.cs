namespace Server.Models.DTO.Responses.GeneralPractitionerPortal
{
    /// <summary>Confirms creation without returning patient or medical information.</summary>
    public record CreatedReferralDTO(int Id, string Status, DateTime CreatedAtUtc);
}
