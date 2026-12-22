namespace Server.Models.Users
{
    public class GeneralPractitioner
    {
        public int Id { get; set; }

        public int UserId { get; set; }

        public User User { get; set; } = null!;

        /// <summary>Dutch care provider code (8 digits).</summary>
        public string? AgbCode { get; set; }

        public string? PracticeName { get; set; }

        public string? Email { get; set; }

        public ICollection<Patient> Patients { get; set; }
            = new List<Patient>();

        public ICollection<Referral> Referrals { get; set; }
            = new List<Referral>();
    }
}
