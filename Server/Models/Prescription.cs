namespace Server.Models
{
    /// <summary>A medicine a patient got prescribed, fields as in the data dictionary. Old prescriptions are kept so the patient can look them up (PAT-02a).</summary>
    public class Prescription
    {
        public int Id { get; set; }
        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;
        public int SpecialistId { get; set; }
        public Specialist Specialist { get; set; } = null!;
        public string Medication { get; set; } = string.Empty;
        public string? Dosage { get; set; }
        public string Frequency { get; set; } = string.Empty;
        public int NumberOfDoses { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public string? Instructions { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
