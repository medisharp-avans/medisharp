namespace Server.Models.DTO.Responses.Appointments
{
    /// <summary>A free time slot to move an appointment to (GET /api/appointments/{id}/available-slots). Dutch local time.</summary>
    /// <param name="StartTime">Start of the slot.</param>
    /// <param name="EndTime">End of the slot; the duration is the same as the appointment's.</param>
    public record AvailableSlotDTO(DateTime StartTime, DateTime EndTime);
}
