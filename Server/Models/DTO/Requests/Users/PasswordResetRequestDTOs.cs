using System.ComponentModel.DataAnnotations;

namespace Server.Models.DTO.Requests.Users
{
    /// <summary>Asks for an email with a link to set a new password.</summary>
    public class ForgotPasswordRequestDTO
    {
        [Required(ErrorMessage = "E-mailadres is verplicht.")]
        [EmailAddress(ErrorMessage = "Ongeldig e-mailadres.")]
        [StringLength(100)]
        public string Email { get; set; } = string.Empty;
    }

    /// <summary>Sets a new password with the token from the reset link.</summary>
    public class ResetPasswordRequestDTO
    {
        [Required(ErrorMessage = "De herstellink is ongeldig.")]
        [StringLength(200)]
        public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "Nieuw wachtwoord is verplicht.")]
        [StringLength(128, MinimumLength = MinPasswordLength,
            ErrorMessage = "Het wachtwoord moet minimaal 8 en maximaal 128 tekens lang zijn.")]
        public string NewPassword { get; set; } = string.Empty;

        public const int MinPasswordLength = 8;
    }
}
