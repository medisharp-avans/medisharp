namespace Server.Models.Enums.PatientPortal
{
    /// <summary>Whether a prescription is still running (no end date, or the end date is today or later) or has ended.</summary>
    public enum PrescriptionStatus
    {
        Running,
        Ended
    }
}
