using System.Globalization;
using Server.Models;
using Server.Services.Interfaces;
using Microsoft.Extensions.Options;
using Server.Extensions;
using Server.Models;
using Server.Services.Interfaces;
using Server.Utils;

namespace Server.Services
{
    /// <summary>Builds and sends patient emails for appointment events.</summary>
    public class AppointmentNotificationService : IAppointmentNotificationService
    {
        private readonly IEmailService _emailService;
        private readonly AppointmentNotificationOptions _options;
        private readonly IConfiguration _configuration;

        /// <summary>Creates the notification service with its email sender and configuration.</summary>
        public AppointmentNotificationService(IEmailService emailService, IOptions<AppointmentNotificationOptions> options, IConfiguration configuration)
        {
            _emailService = emailService;
            _options = options.Value;
            _configuration = configuration;
        }

        /// <summary>Sends the patient a confirmation with the appointment details.</summary>
        public Task SendCreatedAsync(Appointment appointment) =>
            SendAppointmentEmailAsync(
                appointment,
                "Bevestiging van uw afspraak van Heelmeesters.",
                "Uw afspraak is ingepland.");

        public Task SendRescheduledAsync(Appointment appointment, DateTime oldStartTime)
        {
            var dutch = CultureInfo.GetCultureInfo("nl-NL");
            var oldStartDutch = ConvertDateTimeTo.DutchTime(oldStartTime);

            return SendAppointmentEmailAsync(
                appointment,
                "Uw afspraak bij Heelmeesters is verplaatst.",
                $"Uw afspraak van {oldStartDutch.ToString("dddd d MMMM yyyy 'om' HH:mm", dutch)} " +
                "is verplaatst. Dit zijn de nieuwe gegevens:");
        }

        public Task SendCancelledAsync(Appointment appointment) =>
            SendAppointmentEmailAsync(
                appointment,
                "Uw afspraak van Heelmeesters is geannuleerd.",
                "De onderstaande afspraak is geannuleerd.");

        private Task SendAppointmentEmailAsync(Appointment appointment, string subject, string message)
        {
            if (!_configuration.IsFeatureEnabled(Feature.AppointmentNotifications))
                return Task.CompletedTask;

            var patient = appointment.Patient
                ?? throw new InvalidOperationException("De patiëntgegevens voor de afspraak ontbreken.");
            var specialist = appointment.Specialist?.User
                ?? throw new InvalidOperationException("De specialistgegevens voor de afspraak ontbreken.");

            // A temporary patient (registered through a referral) has no account, only the data on the patient.
            var email = patient.User?.Email ?? patient.Email;
            if (string.IsNullOrWhiteSpace(email))
                return Task.CompletedTask;
            var name = Patient.FormatDisplayName(patient.FirstName, patient.NamePrefix, patient.LastName,
                patient.User?.FirstName, patient.User?.NamePrefix, patient.User?.LastName);

            var startDutch = ConvertDateTimeTo.DutchTime(appointment.StartTime);
            var endDutch = ConvertDateTimeTo.DutchTime(appointment.EndTime);

            var culture = CultureInfo.GetCultureInfo("nl-NL");
            var date = startDutch.ToString("dddd d MMMM yyyy", culture);
            var body = $"Beste {name},\n\n" +
                $"{message}\n" +
                $"Datum: {date}\n" +
                $"Tijd: {startDutch:HH:mm} - {endDutch:HH:mm}\n" +
                $"Specialist: {specialist.FullName}\n" +
                $"Locatie: {_options.Location}\n\n" +
                "MediSharp";

            return _emailService.SendAsync(email, subject, body);
        }
    }
}