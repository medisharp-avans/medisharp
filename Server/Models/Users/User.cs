using System.ComponentModel.DataAnnotations;

using Server.Models.Claims;
using Server.Models.Enums;

namespace Server.Models.Users
{
    public class User
    {
        public int Id { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        /// <summary>Dutch name prefix such as "van der".</summary>
        public string? NamePrefix { get; set; }

        public string FullName => string.IsNullOrWhiteSpace(NamePrefix) ? $"{FirstName} {LastName}" : $"{FirstName} {NamePrefix} {LastName}";

        public string? PhoneNumber { get; set; }

        public string PasswordHash { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public UserRole Role { get; set; }

        /// <summary>Moment the account was deactivated (UTC), or <c>null</c> while it is active.</summary>
        public DateTime? DeactivatedAt { get; set; }

        public bool IsActive => DeactivatedAt is null;

        public bool TwoFactorEnabled { get; set; }

        public bool IsLockedOut { get; set; } = false;

        public int FailedLoginAttempts { get; set; }

        public string? PasswordResetTokenHash { get; set; }

        public DateTime? PasswordResetTokenExpiresAt { get; set; }

        /// <summary>Moment of the last successful login (UTC).</summary>
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? LastLoginAt { get; set; }

        public Patient? PatientDetails { get; set; }

        public Specialist? SpecialistDetails { get; set; }

        public GeneralPractitioner? GeneralPractitionerDetails { get; set; }
        public AdministrationEmployee? AdministrationEmployeeDetails { get; set; }
    }
}
