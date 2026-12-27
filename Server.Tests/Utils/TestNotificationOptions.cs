using Microsoft.Extensions.Options;
using Server.Services;

namespace Server.Tests.Utils
{
    /// <summary>Appointment options with a test location, for services that show the location.</summary>
    public static class TestNotificationOptions
    {
        public static IOptions<AppointmentNotificationOptions> Create(string location = "Teststraat 1, Den Bosch") =>
            Microsoft.Extensions.Options.Options.Create(new AppointmentNotificationOptions { Location = location });
    }
}
