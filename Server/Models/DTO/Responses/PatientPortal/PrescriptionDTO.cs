namespace Server.Models.DTO.Responses.PatientPortal
{
    /// <summary>One prescription as the patient sees it in their overview.</summary>
    public class PrescriptionDTO
    {
        public int Id { get; set; }
        public string Medication { get; set; } = string.Empty;
        public string? Dosage { get; set; }
        public string Frequency { get; set; } = string.Empty;
        public int NumberOfDoses { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public string? Instructions { get; set; }
        public string SpecialistName { get; set; } = string.Empty;
    }
}
