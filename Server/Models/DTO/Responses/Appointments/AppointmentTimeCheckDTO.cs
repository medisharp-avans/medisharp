namespace Server.Models.DTO.Responses.Appointments
{
    /// <summary>The result of checking a requested appointment time before saving.</summary>
    /// <param name="Available">Whether the appointment can be planned at this time.</param>
    /// <param name="Message">Why it cannot, for the user; <c>null</c> when it can.</param>
    public record AppointmentTimeCheckDTO(bool Available, string? Message);
}
