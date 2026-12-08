using System.Net.Mail;

namespace Server.Configuration
{
    /// <summary>
    /// SMTP settings from the "Smtp" configuration section (one Purelymail account).
    /// Set the password via user-secrets locally or the <c>Smtp__Password</c> environment variable, never in appsettings.json.
    /// </summary>
    public class SMTPOptions 
    {
        public const string SectionName = "SMTP";

        public string Host { get; set; } = "smtp.purelymail.com";

        /// <summary>587 = STARTTLS. Port 465 (implicit TLS) is not supported by <see cref="SmtpClient"/>.</summary>
        public int Port { get; set; } = 587;

        /// <summary>The full Purelymail address, also used as sender.</summary>
        public string Username { get; set; } = string.Empty;

        public string Password { get; set; } = string.Empty;

        public string FromName { get; set; } = "MediSharp";

        /// <summary>
        /// When set, emails are written as .eml files to this folder instead of being sent (relative to the content root).
        /// The 'Tests' launch profile uses it so the end-to-end tests can read the login code.
        /// </summary>
        public string PickupDirectory { get; set; } = string.Empty;
    }
}
