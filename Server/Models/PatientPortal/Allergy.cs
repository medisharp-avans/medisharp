
namespace Server.Models.PatientPortal
{
    /// <summary>Allergy of a patient, PAT-04 (table allergies).</summary>
    public class Allergy
    {
        public int Id { get; set; }

        public int PatientId { get; set; }

        public Patient Patient { get; set; } = null!;

        public int AddedById { get; set; }

        public User AddedBy { get; set; } = null!;

        public Allergen Description { get; set; }

        public DateTime AddedAt { get; set; } = DateTime.UtcNow;
    }
}
