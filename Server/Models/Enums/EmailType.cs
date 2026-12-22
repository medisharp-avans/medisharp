namespace Server.Models.Enums
{
    /// <summary>Kind of e-mail that was sent (lookup table email_type).</summary>
    public enum EmailType
    {
        AppointmentCreated,
        AppointmentChanged,
        AppointmentCancelled,
        Invoice,
        PaymentReminder
    }
}
