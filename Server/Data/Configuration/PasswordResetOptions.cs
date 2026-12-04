using System.ComponentModel.DataAnnotations;

namespace Server.Configuration
{
    public class PasswordResetOptions
    {
        public const string SectionName = "PasswordReset";

        [Required]
        [Url]
        public string ClientUrl { get; set; } = string.Empty;

        /// <summary>How long the link in the email works.</summary>
        [Range(5, 1440)]
        public int TokenMinutes { get; set; } = 10;
    }
}
