using System.ComponentModel.DataAnnotations;

namespace Server.Services
{
    /// <summary>Configuration for appointment notification messages.</summary>
    public class AppointmentNotificationOptions
    {
        public const string SectionName = "AppointmentNotifications";

        [Required]
        public string Location { get; set; } = string.Empty;
    }
}
