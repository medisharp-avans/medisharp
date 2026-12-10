namespace Server.Models.Claims
{
    /// <summary>An administration employee of the hospital with a user account (table hospital_employees). Reviews claims and sends claim batches.</summary>
    public class AdministrationEmployee
    {
        public int Id { get; set; }

        public int UserId { get; set; }
        public User User { get; set; } = null!;

        public ICollection<Claim> ReviewedClaims { get; set; } = new List<Claim>();
        public ICollection<ClaimBatch> SentClaimBatches { get; set; } = new List<ClaimBatch>();
    }
}
