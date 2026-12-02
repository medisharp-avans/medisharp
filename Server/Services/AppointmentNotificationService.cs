using System.Globalization;
using Server.Models;
using Server.Services.InterFaces;
using Microsoft.Extensions.Options;

namespace Server.Services
{
    /// <summary>Builds and sends patient emails for appointment events.</summary>
    public class AppointmentNotificationService : IAppointmentNotificationService
    {
        private readonly IEmailService _emailService;
        private readonly AppointmentNotificationOptions _options;

        /// <summary>Creates the notification service with its email sender and configuration.</summary>
        public AppointmentNotificationService(IEmailService emailService, IOptions<AppointmentNotificationOptions> options)
        {
            _emailService = emailService;
            _options = options.Value;
        }

        /// <summary>Sends the patient a confirmation with the appointment details.</summary>
        public Task SendCreatedAsync(Appointment appointment)
        {
            var patient = appointment.Patient?.User
                ?? throw new InvalidOperationException("De patiëntgegevens voor de afspraak ontbreken.");
            var specialist = appointment.Specialist?.User
                ?? throw new InvalidOperationException("De specialistgegevens voor de afspraak ontbreken.");

            var culture = CultureInfo.GetCultureInfo("nl-NL");
            var date = appointment.StartTime.ToString("dddd d MMMM yyyy", culture);
            var body = $"Beste {patient.FullName},\n\n" +
                "Uw afspraak is ingepland.\n" +
                $"Datum: {date}\n" +
                $"Tijd: {appointment.StartTime:HH:mm} - {appointment.EndTime:HH:mm}\n" +
                $"Specialist: {specialist.FullName}\n" +
                $"Locatie: {_options.Location}\n\n" +
                "MediSharp";

            return _emailService.SendAsync(
                patient.Email,
                "Bevestiging van uw afspraak bij MediSharp",
                body);
        }
    }
}
