
namespace Server.Models
{
    public class Patient
    {
        public int Id { get; set; }

        public int? UserId { get; set; }

        public User? User { get; set; }

        /// <summary>A patient without a user account, such as one registered through a referral.</summary>
        public bool IsTemporaryPatient { get; set; }

        public string Bsn { get; set; } = string.Empty;

        public string? PhoneNumber { get; set; }

        /// <summary>The structured name used in referrals, including for patients with an account.</summary>
        public string? FirstName { get; set; }

        public string? NamePrefix { get; set; }

        public string? LastName { get; set; }

        public string? PostalCode { get; set; }

        public string? HouseNumber { get; set; }

        /// <summary>Contact email, required for non-temporary patients. A linked account provides the current email.</summary>
        public string? Email { get; set; }

        public string Address { get; set; } = string.Empty;

        public string City { get; set; } = string.Empty;

        public int? GeneralPractitionerId { get; set; }

        public GeneralPractitioner? GeneralPractitioner { get; set; }

        public bool HasInsurance { get; set; } = true;

        /// <summary>Policy number at the insurer. Only filled when <see cref="HasInsurance"/> is true.</summary>
        public string? EncryptedPolicyNumber { get; set; }

        public ICollection<Referral> Referrals { get; set; }
            = new List<Referral>();

        public ICollection<Appointment> Appointments { get; set; }
            = new List<Appointment>();

        internal static string? FormatDisplayName(string? firstName, string? namePrefix, string? lastName,
            string? accountFirstName, string? accountLastName)
        {
            if (firstName is not null && lastName is not null)
                return namePrefix is null ? $"{firstName} {lastName}" : $"{firstName} {namePrefix} {lastName}";

            return accountFirstName is null ? null : $"{accountFirstName} {accountLastName}";
        }
    }
}
