namespace Server.Models.PatientPortal
{
    /// <summary>Medication that can be prescribed (table medications).</summary>
    public class Medication
    {
        public int Id { get; set; }

        public string Name { get; set; } = string.Empty;

        public MedicationForm Form { get; set; }

        public string Strength { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;
    }
}
