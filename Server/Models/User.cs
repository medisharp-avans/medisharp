using System.ComponentModel.DataAnnotations;

using Server.Models.Claims;
using Server.Models.Enums;

namespace Server.Models
{
    public class User
    {
        public int Id { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public string FullName => $"{FirstName} {LastName}";

        public string PasswordHash { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public UserRole Role { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime? DeactivatedAt { get; set; }

        public bool IsLockedOut { get; set; } = false;

        public int FailedLoginAttempts { get; set; }

        public string? PasswordResetTokenHash { get; set; }

        public DateTime? PasswordResetTokenExpiresAt { get; set; }

        /// <summary>Moment of the last successful login (UTC).</summary>
        public DateTime? LastLoginAt { get; set; }

        public Patient? PatientDetails { get; set; }

        public Specialist? SpecialistDetails { get; set; }

        public GeneralPractitioner? GeneralPractitionerDetails { get; set; }

        public AdministrationEmployee? AdministrationEmployeeDetails { get; set; }
    }
}
