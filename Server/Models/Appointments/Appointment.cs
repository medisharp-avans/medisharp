
namespace Server.Models.Appointments
{
    public class Appointment
    {
        public int Id { get; set; }
        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;
        public int SpecialistId { get; set; }
        public Specialist Specialist { get; set; } = null!;
        public int? ReferralId { get; set; }
        public Referral? Referral { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public AppointmentStatus Status { get; set; }

        public int? CancelledById { get; set; }
        public User? CancelledBy { get; set; }
        public DateTime? CancelledAt { get; set; }
        public ICollection<Note> Notes { get; set; } = new List<Note>();

        /// <summary>Care code of the treatment (care_code in the EER).</summary>
        public string TreatmentCode { get; set; } = string.Empty;
        public TreatmentCode TreatmentCodeDetails { get; set; } = null!;

        public string Type { get; set; } = "Consult";

        /// <summary>The patient cancelled within 24 hours before the start.</summary>
        public bool IsLateCancellation { get; set; }

        public bool IsAutoScheduled { get; set; }
    }
}
