namespace Server.Models.DTO.Responses.Appointments
{
    /// <summary>Answer of POST /api/appointments/{id}/reschedule: the new times of the appointment (Dutch local time).</summary>
    public record RescheduleAppointmentResultDTO(int Id, DateTime StartTime, DateTime EndTime);
}
