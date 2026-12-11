using Microsoft.Extensions.Options;
using Moq;
using Server.Models;
using Server.Services;
using Server.Services.InterFaces;

namespace Server.Tests.Unit
{
    [TestClass]
    public class AppointmentNotificationServiceTests
    {
        [TestMethod]
        public async Task SendCreatedAsync_IncludesAppointmentDetailsInPatientEmail()
        {
            var emailService = new Mock<IEmailService>();
            var service = new AppointmentNotificationService(
                emailService.Object,
                Options.Create(new AppointmentNotificationOptions
                {
                    Location = "Onderwijsboulevard 215, 5223 DE 's-Hertogenbosch"
                }));
            var appointment = new Appointment
            {
                StartTime = new DateTime(2027, 1, 12, 10, 0, 0),
                EndTime = new DateTime(2027, 1, 12, 11, 0, 0),
                Patient = new Patient
                {
                    User = new User
                    {
                        Email = "patient@example.test",
                        FirstName = "Test",
                        LastName = "Patient"
                    }
                },
                Specialist = new Specialist
                {
                    User = new User { FirstName = "Test", LastName = "Specialist" }
                }
            };

            await service.SendCreatedAsync(appointment);

            emailService.Verify(email => email.SendAsync(
                "patient@example.test",
                "Bevestiging van uw afspraak van Heelmeesters.",
                It.Is<string>(body =>
                    body.Contains("dinsdag 12 januari 2027")
                    && body.Contains("10:00 - 11:00")
                    && body.Contains("Test Specialist")
                    && body.Contains("Onderwijsboulevard 215, 5223 DE 's-Hertogenbosch"))),
                Times.Once);
        }
    }
}
