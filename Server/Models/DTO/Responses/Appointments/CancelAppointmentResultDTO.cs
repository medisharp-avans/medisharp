namespace Server.Models.DTO.Responses.Appointments
{
    /// <summary>Answer of POST /api/appointments/{id}/cancel.</summary>
    /// <param name="Id">The cancelled appointment.</param>
    /// <param name="Status">"Geannuleerd" or "TeLaatGeannuleerd".</param>
    /// <param name="CostsForPatient">
    /// True for a late cancellation by the patient: the costs are invoiced to the patient instead of the insurer (DEC-04).
    /// </param>
    public record CancelAppointmentResultDTO(int Id, string Status, bool CostsForPatient);
}
