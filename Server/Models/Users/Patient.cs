namespace Server.Models.Users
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

        public int? GeneralPractitionerId { get; set; }

        public GeneralPractitioner? GeneralPractitioner { get; set; }

        /// <summary>A patient with a policy number is insured.</summary>
        public bool HasInsurance => !string.IsNullOrWhiteSpace(EncryptedPolicyNumber);

        public DateOnly? DateOfBirth { get; set; }

        /// <summary>Registered in an emergency, without a GP or referral (AFS-05).</summary>
        public bool IsEmergencyRegistration { get; set; }

        public ICollection<Allergy> Allergies { get; set; } = new List<Allergy>();

        public ICollection<Invitation> Invitations { get; set; } = new List<Invitation>();

        public ICollection<ResearchResult> ResearchResults { get; set; } = new List<ResearchResult>();

        public ICollection<Prescription> Prescriptions { get; set; } = new List<Prescription>();

        /// <summary>Policy number at the insurer. Only filled when <see cref="HasInsurance"/> is true.</summary>
        public string? EncryptedPolicyNumber { get; set; }

        public ICollection<Referral> Referrals { get; set; }
            = new List<Referral>();

        public ICollection<Appointment> Appointments { get; set; }
            = new List<Appointment>();

        internal static string? FormatDisplayName(string? firstName, string? namePrefix, string? lastName,
            string? accountFirstName, string? accountNamePrefix, string? accountLastName)
        {
            if (firstName is not null && lastName is not null)
                return namePrefix is null ? $"{firstName} {lastName}" : $"{firstName} {namePrefix} {lastName}";

            if (accountFirstName is null)
                return null;

            return accountNamePrefix is null
                ? $"{accountFirstName} {accountLastName}"
                : $"{accountFirstName} {accountNamePrefix} {accountLastName}";
        }
    }
}
