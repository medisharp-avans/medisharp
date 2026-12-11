using Server.Models.Claims_and_invoices;

namespace Server.Models
{
    /// <summary>A hospital staff member with a user account (table hospital_employees). Reviews claims and sends claim batches.</summary>
    public class AdministrationEmployee
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public User User { get; set; } = null!;
        public ICollection<Claim> ReviewedClaims { get; set; } = new List<Claim>();
        public ICollection<ClaimBatch> SentClaimBatches { get; set; } = new List<ClaimBatch>();
    }
}
