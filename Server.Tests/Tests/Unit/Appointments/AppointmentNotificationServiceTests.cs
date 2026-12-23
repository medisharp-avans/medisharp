using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Moq;
using Server.Extensions;
using Server.Models;
using Server.Services;
using Server.Services.Interfaces;

namespace Server.Tests.Tests.Unit.Appointments
{
    [TestClass]
    public class AppointmentNotificationServiceTests
    {
        private const string Location = "Onderwijsboulevard 215, 5223 DE 's-Hertogenbosch";
        private Mock<IEmailService> _emailService = null!;
        private AppointmentNotificationService _service = null!;

        [TestInitialize]
        public void Setup()
        {
            _emailService = new Mock<IEmailService>();
            _service = new AppointmentNotificationService(
                _emailService.Object,
                Microsoft.Extensions.Options.Options.Create(new AppointmentNotificationOptions
                {
                    Location = Location
                }),
                ConfigurationForNotifications(true));
        }

        private static IConfiguration ConfigurationForNotifications(bool enabled) =>
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    [$"{FeatureFlags.SectionName}:{Feature.AppointmentNotifications}"] = enabled.ToString()
                })
                .Build();

        private static DateTime Utc(int year, int month, int day, int hour, int minute) =>
            new(year, month, day, hour, minute, 0, DateTimeKind.Utc);

        [TestMethod]
        public async Task SendCreatedAsync_ValidAppointment_EmailContainsAppointmentDetails()
        {
            var appointment = new Appointment
            {
                StartTime = Utc(2026, 12, 14, 9, 0),
                EndTime = Utc(2026, 12, 14, 9, 30),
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

            await _service.SendCreatedAsync(appointment);

            _emailService.Verify(email => email.SendAsync(
                "patient@example.test",
                "Bevestiging van uw afspraak van Heelmeesters.",
                It.Is<string>(body =>
                    body.Contains("maandag 14 december 2026")
                    && body.Contains("10:00 - 10:30")
                    && body.Contains("Test Specialist")
                    && body.Contains(Location))),
                Times.Once);
        }

        [TestMethod]
        public async Task SendRescheduledAsync_ValidAppointment_EmailContainsUpdatedTime()
        {
            var oldStartTime = Utc(2026, 12, 14, 9, 0);
            var appointment = new Appointment
            {
                StartTime = Utc(2026, 12, 15, 10, 0),
                EndTime = Utc(2026, 12, 15, 10, 30),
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

            await _service.SendRescheduledAsync(appointment, oldStartTime);

            _emailService.Verify(email => email.SendAsync(
                "patient@example.test",
                "Uw afspraak bij Heelmeesters is verplaatst.",
                It.Is<string>(body =>
                    body.Contains("dinsdag 15 december 2026")
                    && body.Contains("11:00 - 11:30")
                    && body.Contains("Test Specialist")
                    && body.Contains(Location))),
                Times.Once);
        }

        [TestMethod]
        public async Task SendCancelledAsync_ValidAppointment_EmailCancell()
        {
            var appointment = new Appointment
            {
                StartTime = Utc(2026, 12, 15, 10, 0),
                EndTime = Utc(2026, 12, 15, 10, 30),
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

            await _service.SendCancelledAsync(appointment);

            _emailService.Verify(email => email.SendAsync(
                "patient@example.test",
                "Uw afspraak van Heelmeesters is geannuleerd.",
                It.Is<string>(body =>
                    body.Contains("dinsdag 15 december 2026")
                    && body.Contains("11:00 - 11:30")
                    && body.Contains("Test Specialist")
                    && body.Contains(Location))),
                Times.Once);
        }

        [TestMethod]
        public async Task SendCreatedAsync_TemporaryPatientWithoutAccount_EmailsThePatientAddress()
        {
            var appointment = new Appointment
            {
                StartTime = Utc(2026, 12, 14, 9, 0),
                EndTime = Utc(2026, 12, 14, 9, 30),
                Patient = new Patient
                {
                    IsTemporaryPatient = true,
                    FirstName = "Noor",
                    LastName = "Testpersoon",
                    Email = "noor@example.test"
                },
                Specialist = new Specialist
                {
                    User = new User { FirstName = "Test", LastName = "Specialist" }
                }
            };

            await _service.SendCreatedAsync(appointment);

            _emailService.Verify(email => email.SendAsync(
                "noor@example.test",
                It.IsAny<string>(),
                It.Is<string>(body => body.Contains("Beste Noor Testpersoon"))),
                Times.Once);
        }

        [TestMethod]
        public async Task SendCreatedAsync_FeatureDisabled_DoesNotSendEmail()
        {
            var service = new AppointmentNotificationService(
                _emailService.Object,
                Microsoft.Extensions.Options.Options.Create(new AppointmentNotificationOptions
                {
                    Location = Location
                }),
                ConfigurationForNotifications(false));

            await service.SendCreatedAsync(new Appointment());

            _emailService.Verify(email => email.SendAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        }
    }
}