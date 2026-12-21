namespace Server.Models.GeneralPractitionerPortal
{
    /// <summary>A prescription of a specialist (table prescriptions).</summary>
    public class Prescription
    {
        public int Id { get; set; }
        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;
        public int SpecialistId { get; set; }
        public Specialist Specialist { get; set; } = null!;
        public int MedicationId { get; set; }
        public Medication Medication { get; set; } = null!;
        public string? Dosage { get; set; }
        public string Frequency { get; set; } = string.Empty;
        public int NumberOfDoses { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public string? Instructions { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
