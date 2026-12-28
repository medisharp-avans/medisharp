using System.Text.Json.Serialization;
using Server.Models.Enums;

namespace Server.Models.DTO.Responses
{
    /// <summary>An account as the system administrator sees it, without secrets such as the password hash.</summary>
    public class UserAccountDTO
    {
        public int Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public UserRole Role { get; set; }

        /// <summary>The specialism of a specialist; <c>null</c> for every other role.</summary>
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public Specialism? Specialism { get; set; }

        /// <summary>False for a deactivated account (BEH-04): it cannot log in, but its data is kept.</summary>
        public bool IsActive { get; set; }

        /// <summary>When the account was deactivated (UTC), or <c>null</c>.</summary>
        public DateTime? DeactivatedAt { get; set; }

        /// <summary>True when the account is blocked after too many wrong passwords (BEH-03).</summary>
        public bool IsLockedOut { get; set; }

        /// <summary>The last successful login (UTC), or <c>null</c> when the user never logged in.</summary>
        public DateTime? LastLoginAt { get; set; }
    }

    /// <summary>A new account with its first password, which is shown once and never stored in plain text.</summary>
    public class CreatedUserDTO
    {
        public UserAccountDTO User { get; set; } = new();

        /// <summary>Give this to the new employee. Only its hash is stored, so it cannot be shown again.</summary>
        public string TemporaryPassword { get; set; } = string.Empty;
    }
}
