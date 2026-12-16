namespace Server.Models
{
    /// <summary>A medicine a patient got prescribed. Old prescriptions are kept so the patient can look them up (PAT-02a).</summary>
    public class Prescription
    {
        public int Id { get; set; }
        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;
        public string Medication { get; set; } = string.Empty;
        public string Dosage { get; set; } = string.Empty;
        public DateTime PrescribedAt { get; set; }
    }
}
