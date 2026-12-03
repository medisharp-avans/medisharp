using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using Microsoft.AspNetCore.DataProtection;
using Server.Models;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Server.Services
{
    public class CalendarSyncService : IAgendaService
    {
        private readonly ICalendarConnectionRepository _connectionRepository;
        private readonly ICalendarEventRepository _eventRepository;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IDataProtector _protector;
        private readonly bool _allowLocalTargets;


        public CalendarSyncService(
            IHttpClientFactory httpClientFactory,
            IDataProtectionProvider protector,
            ICalendarConnectionRepository connectionRepository,
            ICalendarEventRepository eventRepository,
            IHostEnvironment environment)
        {
            _connectionRepository = connectionRepository;
            _eventRepository = eventRepository;
            _httpClientFactory = httpClientFactory;
            _protector = protector.CreateProtector("UserIcalUrls");

            _allowLocalTargets = environment.IsDevelopment() || environment.IsEnvironment("Testing");
        }

        public async Task SaveAndSyncUrlAsync(int userId, string rawUrl)
        {
            var cleanUrl = rawUrl.Trim();
            if (cleanUrl.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase))
                cleanUrl = "https://" + cleanUrl["webcal://".Length..];

            string icsContent;
            try
            {
                if (!Uri.TryCreate(cleanUrl, UriKind.Absolute, out var uri) ||
                    uri.Scheme is not ("http" or "https"))
                    throw new ArgumentException("Ongeldige iCal-link.");

                icsContent = await DownloadCalendarAsync(cleanUrl);

                _ = Calendar.Load(icsContent);
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                throw new ArgumentException(
                    "De agendaprovider blokkeert tijdelijk te veel verzoeken (429). Probeer het over enkele minuten opnieuw.",
                    ex);
            }
            catch (Exception ex) when (ex is not ArgumentException)
            {
                throw new ArgumentException("Ongeldige iCal-link.", ex);
            }

            var encryptedUrl = _protector.Protect(cleanUrl);
            var connection = await _connectionRepository.GetConnectionUser(userId);

            if (connection == null)
                throw new InvalidOperationException("Specialist niet gevonden.");

            connection = await _connectionRepository.UpdateUserCalendarConnection(connection, encryptedUrl);

            await SyncUserEventsAsync(connection, icsContent);
        }

        public async Task SyncUserEventsAsync(Specialist connection, string? preloadedIcs = null)
        {
            if (string.IsNullOrWhiteSpace(connection.EncryptedIcalUrl))
                throw new InvalidOperationException("De specialist heeft geen gekoppelde externe agenda.");

            string url;

            try
            {
                url = _protector.Unprotect(connection.EncryptedIcalUrl);
            }
            catch (CryptographicException ex)
            {
                await _connectionRepository.DisconnectAsync(connection.UserId);
                connection.EncryptedIcalUrl = null;

                throw new InvalidOperationException(
                    "De agenda-koppeling is ongeldig geworden. Koppel je agenda opnieuw.",
                    ex);
            }

            var icsContent = preloadedIcs ?? await DownloadCalendarAsync(url);

            var calendar = Calendar.Load(icsContent);
            var fromUtc = DateTime.UtcNow.AddMonths(-1);
            var toUtc = DateTime.UtcNow.AddMonths(6);

            var startCal = new CalDateTime(fromUtc, "UTC");
            var endCal = new CalDateTime(toUtc, "UTC");

            var options = new EvaluationOptions
            {
                MaxUnmatchedIncrementsLimit = 1000
            };

            var occurrences = calendar.GetOccurrences(startCal, options)
                .TakeWhile(occ => occ.Period.StartTime <= endCal)
                .Take(2000)
                .ToList();

            var fetchedEvents = new Dictionary<string, ExternalCalendarEvent>();

            foreach (var occ in occurrences)
            {
                if (occ.Source is not CalendarEvent ev) continue;

                var startUtc = occ.Period.StartTime.AsUtc;
                var endUtc = ResolveEndUtc(ev, startUtc, occ.Period.EndTime?.AsUtc);

                var uid = $"{ev.Uid}_{startUtc:yyyyMMddTHHmmssZ}";
                fetchedEvents[uid] = new ExternalCalendarEvent
                {
                    SpecialistId = connection.Id,
                    ExternalUid = uid,
                    Title = ev.Summary ?? "Bezet",
                    StartUtc = startUtc,
                    EndUtc = endUtc,
                    IsAllDay = ev.IsAllDay
                };
            }

            // Database-afhandeling uitbesteed aan de repository
            await _eventRepository.SyncEventsAsync(
                connection.Id,
                fromUtc,
                toUtc,
                fetchedEvents,
                connection);
        }

        public async Task<bool> IsConnectedAsync(int userId)
        {
            var specialist = await _connectionRepository.GetConnectionUser(userId);

            return specialist?.EncryptedIcalUrl != null;
        }

        public Task DisconnectAsync(int userId)
        {
            return _connectionRepository.DisconnectAsync(userId);
        }

        private static DateTime ResolveEndUtc(CalendarEvent ev, DateTime startUtc, DateTime? periodEndUtc)
        {
            // 1. Het einde dat Ical.Net voor dit voorkomen heeft uitgerekend (nu leeg)
            if (periodEndUtc is { } fromPeriod && fromPeriod > startUtc)
                return fromPeriod;

            // 2. De lengte van het evenement zelf (DTEND - DTSTART) toegepast op dit voorkomen.
            //    Dit werkt ook voor herhalende afspraken.
            if (ev.DtEnd is { } dtEnd && ev.DtStart is { } dtStart)
            {
                var length = dtEnd.AsUtc - dtStart.AsUtc;
                if (length > TimeSpan.Zero) return startUtc + length;
            }

            // 3. Geen einde opgegeven: een hele dag duurt één dag, anders geen duur
            return ev.IsAllDay ? startUtc.AddDays(1) : startUtc;
        }

        /// <summary>
        /// Downloads an external iCal calendar after validating its URL and destination IP addresses.
        /// Only HTTPS URLs pointing to publicly reachable IP addresses are allowed.
        /// </summary>
        /// <param name="rawUrl">The URL of the external iCal calendar.</param>
        /// <returns>The downloaded iCal calendar content.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when the URL is invalid, uses an unsupported scheme, points to an unsafe IP address,
        /// or does not contain valid calendar content.
        /// </exception>
        /// <exception cref="HttpRequestException">
        /// Thrown when the HTTP request fails.
        /// </exception>
        /// <exception cref="TaskCanceledException">
        /// Thrown when the HTTP request exceeds the configured timeout.
        /// </exception>
        private async Task<string> DownloadCalendarAsync(string rawUrl)
        {
            if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                    !(uri.Scheme == Uri.UriSchemeHttps ||
                        (_allowLocalTargets && uri.Scheme == Uri.UriSchemeHttp)))
            {
                throw new ArgumentException("Ongeldige iCal-link.");
            }

            var addresses = await Dns.GetHostAddressesAsync(uri.Host);

            if (addresses.Length == 0 ||
                addresses.Any(a => IsUnsafeAddress(a) && !(_allowLocalTargets && IPAddress.IsLoopback(a))))
            {
                throw new ArgumentException("Ongeldige iCal-link.");
            }


            var client = _httpClientFactory.CreateClient("Ical");

            var content = await client.GetStringAsync(uri);

            if (!content.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Ongeldige iCal-link.");

            return content;
        }

        /// <summary>
        /// Determines whether an IP address belongs to a restricted network range.
        /// Loopback, private, link-local and other unsupported addresses are considered unsafe.
        /// </summary>
        /// <param name="address">The IP address to validate.</param>
        /// <returns>
        /// <see langword="true"/> if the address is unsafe or unsupported; otherwise,
        /// <see langword="false"/>.
        /// </returns>
        private static bool IsUnsafeAddress(IPAddress address)
        {
            if (address.IsIPv4MappedToIPv6)
                address = address.MapToIPv4();

            if (IPAddress.IsLoopback(address))
                return true;

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                var bytes = address.GetAddressBytes();

                return bytes[0] == 10 ||
                       bytes[0] == 127 ||
                       (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) ||
                       (bytes[0] == 192 && bytes[1] == 168) ||
                       (bytes[0] == 169 && bytes[1] == 254) ||
                       bytes[0] == 0;
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                var bytes = address.GetAddressBytes();

                return address.IsIPv6LinkLocal ||
                       address.IsIPv6SiteLocal ||
                       address.IsIPv6Multicast ||
                       address.Equals(IPAddress.IPv6Any) ||
                       (bytes[0] & 0xFE) == 0xFC;
            }

            return true;
        }
    }
}
