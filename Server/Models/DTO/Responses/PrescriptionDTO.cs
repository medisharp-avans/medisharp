namespace Server.Models.DTO.Responses
{
    /// <summary>One prescription as the patient sees it in their overview.</summary>
    public class PrescriptionDTO
    {
        public int Id { get; set; }
        public string Medication { get; set; } = string.Empty;
        public string Dosage { get; set; } = string.Empty;
        public DateTime PrescribedAt { get; set; }
    }
}
