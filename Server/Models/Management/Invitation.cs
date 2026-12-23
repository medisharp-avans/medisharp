
namespace Server.Models.Management
{
    /// <summary>Invitation for a patient to create an account, PAT-06 (table invitations).</summary>
    public class Invitation
    {
        public int Id { get; set; }

        public int PatientId { get; set; }

        public Patient Patient { get; set; } = null!;

        public string Email { get; set; } = string.Empty;

        /// <summary>Only the hash of the token is stored, like the refresh tokens.</summary>
        public string TokenHash { get; set; } = string.Empty;

        public DateTime SentAt { get; set; } = DateTime.UtcNow;

        public DateTime ExpiresAt { get; set; }

        public DateTime? UsedAt { get; set; }
    }
}
