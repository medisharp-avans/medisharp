using Server.Models;

namespace Server.Services.InterFaces
{
    public interface IAppointmentNotificationService
    {
        Task SendCreatedAsync(Appointment appointment);
    }
}
