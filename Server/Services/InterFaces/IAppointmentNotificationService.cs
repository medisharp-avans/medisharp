using Server.Models;

namespace Server.Services.Interfaces
{
    public interface IAppointmentNotificationService
    {
        Task SendCreatedAsync(Appointment appointment);
        Task SendRescheduledAsync(Appointment appointment, DateTime oldStartTime);
        Task SendCancelledAsync(Appointment appointment);
    }
}
