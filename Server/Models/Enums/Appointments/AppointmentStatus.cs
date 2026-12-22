namespace Server.Models.Enums.Appointments
{
    public enum AppointmentStatus
    {
        Ingepland,
        Geannuleerd,
        Voltooid,

        /// <summary>
        /// Cancelled by the patient less than 24 hours before the start (AC-AFS-04a_5).
        /// The costs are invoiced to the patient instead of the insurer (DEC-04).
        /// </summary>
        TeLaatGeannuleerd
    }
}
