using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;
using Ical.Net.Evaluation;
using Ical.Net.Serialization.DataTypes;
using Microsoft.AspNetCore.DataProtection;
using Server.Models;
using Server.Repositories.InterFaces;
using Server.Services.InterFaces;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.RegularExpressions;


namespace Server.Services
{
    public class CalendarSyncService(
        IHttpClientFactory httpClientFactory,
        IDataProtectionProvider protector,
        ICalendarConnectionRepository connectionRepository,
        ICalendarEventRepository eventRepository,
        IHostEnvironment environment) : IAgendaService
    {
        internal const int StandardSyncMonths = 6;
        private const int MaxCalendarOccurrences = 2000;
        private const string BusyPeriodsProperty = "X-MEDISHARP-BUSY-PERIODS";
        private static readonly TimeSpan PlanningDownloadBudget = TimeSpan.FromSeconds(5);

        private readonly IDataProtector _protector =
            protector.CreateProtector("UserIcalUrls");

        private readonly bool _allowLocalTargets =
            environment.IsDevelopment() || environment.IsEnvironment("Testing");

        // The service is scoped. A referral can check multiple periods of the same freshly downloaded feed.
        private readonly Dictionary<int, Calendar> _planningCalendars = [];
        private readonly Stopwatch _planningDownloads = new();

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
                    throw new ArgumentException("De iCal/ICS-link kon niet worden gevonden.");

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
                throw new ArgumentException("De iCal/ICS-link kon niet worden gevonden.", ex);
            }

            var encryptedUrl = _protector.Protect(cleanUrl);
            var connection = await connectionRepository.GetConnectionUser(userId);

            if (connection == null)
                throw new InvalidOperationException("Specialist niet gevonden.");

            connection = await connectionRepository.UpdateUserCalendarConnection(connection, encryptedUrl);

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
                await connectionRepository.DisconnectAsync(connection.UserId);
                connection.EncryptedIcalUrl = null;

                throw new InvalidOperationException(
                    "De agenda-koppeling is ongeldig geworden. Koppel je agenda opnieuw.",
                    ex);
            }

            var icsContent = preloadedIcs ?? await DownloadCalendarAsync(url);

            // Calendar.Load returns null when the content is not a valid iCalendar file.
            var calendar = LoadCalendar(icsContent)
                ?? throw new InvalidOperationException(
                    "De agenda kon niet worden gelezen. Controleer de agendalink en koppel je agenda opnieuw.");
            var synchronizedAtUtc = DateTime.UtcNow;
            var fromUtc = synchronizedAtUtc.AddMonths(-1);
            var toUtc = synchronizedAtUtc.AddMonths(StandardSyncMonths);

            var occurrences = GetOccurrences(calendar, fromUtc, toUtc).Take(MaxCalendarOccurrences + 1).ToList();
            if (occurrences.Count > MaxCalendarOccurrences)
                throw new InvalidOperationException("De externe agenda bevat te veel afspraken om volledig te synchroniseren.");

            var fetchedEvents = GetCalendarEvents(connection.Id, occurrences);
            if (IsAvailabilityPublication(calendar) && calendar.FreeBusy.Count != 0)
            {
                var publications = GetPublications(calendar);
                var busy = ReadPublishedBusyPeriods(publications, fromUtc, toUtc);
                if (!CoversPeriod(publications, synchronizedAtUtc, toUtc) || busy is null)
                    throw new InvalidOperationException("De externe agenda dekt de synchronisatieperiode niet volledig.");

                foreach (var (start, end) in busy)
                {
                    var uid = $"VFREEBUSY:{start.Ticks}:{end.Ticks}";
                    fetchedEvents[uid] = new ExternalCalendarEvent
                    {
                        SpecialistId = connection.Id,
                        ExternalUid = uid,
                        Title = "Bezet",
                        StartUtc = start,
                        EndUtc = end
                    };
                }
            }

            await eventRepository.SyncEventsAsync(connection.Id, fromUtc, toUtc, fetchedEvents, connection,
                synchronizedAtUtc);
        }

        /// <inheritdoc />
        public async Task<IReadOnlyList<(DateTime Start, DateTime End)>?> GetConfirmedBusyIntervalsAsync(
            Specialist connection, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(connection.EncryptedIcalUrl)) return null;

            try
            {
                if (!_planningCalendars.TryGetValue(connection.Id, out var calendar))
                {
                    if (!_planningDownloads.IsRunning) _planningDownloads.Start();
                    var remaining = PlanningDownloadBudget - _planningDownloads.Elapsed;
                    if (remaining <= TimeSpan.Zero) return null;
                    using var download = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    download.CancelAfter(remaining);

                    var url = _protector.Unprotect(connection.EncryptedIcalUrl);
                    var content = await DownloadCalendarAsync(url, download.Token);
                    calendar = LoadCalendar(content);
                    if (calendar is null) return null;
                    _planningCalendars.Add(connection.Id, calendar);
                }

                if (!IsAvailabilityPublication(calendar)) return null;

                // Only a published VFREEBUSY window establishes coverage. Event dates alone do not.
                var publications = GetPublications(calendar);
                if (!CoversPeriod(publications, fromUtc, toUtc)) return null;
                var busy = ReadPublishedBusyPeriods(publications, fromUtc, toUtc);
                if (busy is null) return null;

                var occurrences = GetOccurrences(calendar, fromUtc, toUtc)
                    .Take(MaxCalendarOccurrences + 1).ToArray();
                if (occurrences.Length > MaxCalendarOccurrences) return null;

                busy.AddRange(GetCalendarEvents(connection.Id, occurrences).Values
                    .Select(item => (item.StartUtc, item.EndUtc)));
                return busy;
            }
            catch (Exception ex) when (ex is HttpRequestException or SocketException or CryptographicException or
                ArgumentException or FormatException or InvalidOperationException or EvaluationException ||
                ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }

        private static Calendar? LoadCalendar(string content)
        {
            // Ical.Net 5.2.4 drops FREEBUSY values. Keep them as text for its period serializer.
            content = Regex.Replace(content, "^FREEBUSY(?=[;:])", BusyPeriodsProperty,
                RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return Calendar.Load(content);
        }

        private static bool IsAvailabilityPublication(Calendar calendar) =>
            string.IsNullOrEmpty(calendar.Method) ||
            string.Equals(calendar.Method, "PUBLISH", StringComparison.OrdinalIgnoreCase);

        private static FreeBusy[] GetPublications(Calendar calendar) =>
            calendar.FreeBusy.Where(window => window.DtStart is { IsUtc: true, HasTime: true } &&
                    window.DtEnd is { IsUtc: true, HasTime: true } && window.DtEnd.AsUtc > window.DtStart.AsUtc)
                .OrderBy(window => window.DtStart!.AsUtc).ToArray();

        private static bool CoversPeriod(IEnumerable<FreeBusy> publications, DateTime fromUtc, DateTime toUtc)
        {
            var coveredUntil = fromUtc;
            foreach (var window in publications)
            {
                if (window.DtStart!.AsUtc > coveredUntil) break;
                if (window.DtEnd!.AsUtc > coveredUntil) coveredUntil = window.DtEnd.AsUtc;
                if (coveredUntil >= toUtc) return true;
            }

            return false;
        }

        private static List<(DateTime Start, DateTime End)>? ReadPublishedBusyPeriods(
            IEnumerable<FreeBusy> publications, DateTime fromUtc, DateTime toUtc)
        {
            var busy = new List<(DateTime Start, DateTime End)>();
            var serializer = new PeriodSerializer();
            var properties = publications.SelectMany(window => window.Properties)
                .Where(property => property.Name == BusyPeriodsProperty &&
                    !string.Equals(property.Parameters.Get("FBTYPE"), "FREE", StringComparison.OrdinalIgnoreCase));

            foreach (var property in properties)
            foreach (var entry in property.Values)
            {
                if (entry is not string periods) return null;
                foreach (var value in periods.Split(','))
                {
                    using var reader = new StringReader(value);
                    if (serializer.Deserialize(reader) is not Period period ||
                        period.StartTime is not { IsUtc: true } start ||
                        period.EffectiveEndTime is not { IsUtc: true } end || end.AsUtc <= start.AsUtc) return null;
                    if (start.AsUtc > toUtc || end.AsUtc <= fromUtc) continue;
                    busy.Add((start.AsUtc, end.AsUtc));
                    if (busy.Count > MaxCalendarOccurrences) return null;
                }
            }

            return busy;
        }

        private static IEnumerable<Occurrence> GetOccurrences(Calendar calendar, DateTime fromUtc, DateTime toUtc)
        {
            var startCal = new CalDateTime(fromUtc, "UTC");
            var endCal = new CalDateTime(toUtc, "UTC");
            var options = new EvaluationOptions
            {
                MaxUnmatchedIncrementsLimit = 1000
            };

            return calendar.GetOccurrences(startCal, options).TakeWhile(occ => occ.Period.StartTime <= endCal);
        }

        private static Dictionary<string, ExternalCalendarEvent> GetCalendarEvents(int specialistId,
            IEnumerable<Occurrence> occurrences)
        {
            var fetchedEvents = new Dictionary<string, ExternalCalendarEvent>();

            foreach (var occ in occurrences)
            {
                if (occ.Source is not CalendarEvent ev) continue;

                var startUtc = occ.Period.StartTime.AsUtc;
                var endUtc = ResolveEndUtc(ev, startUtc, occ.Period.EndTime?.AsUtc);

                var uid = $"{ev.Uid}_{startUtc:yyyyMMddTHHmmssZ}";
                fetchedEvents[uid] = new ExternalCalendarEvent
                {
                    SpecialistId = specialistId,
                    ExternalUid = uid,
                    Title = ev.Summary ?? "Bezet",
                    StartUtc = startUtc,
                    EndUtc = endUtc,
                    IsAllDay = ev.IsAllDay
                };
            }

            return fetchedEvents;
        }

        public async Task<bool> IsConnectedAsync(int userId)
        {
            var specialist = await connectionRepository.GetConnectionUser(userId);

            return specialist?.EncryptedIcalUrl != null;
        }

        public Task DisconnectAsync(int userId)
        {
            return connectionRepository.DisconnectAsync(userId);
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
        /// <param name="cancellationToken">Cancels DNS resolution and the HTTP request.</param>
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
        private async Task<string> DownloadCalendarAsync(string rawUrl, CancellationToken cancellationToken = default)
        {
            if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) ||
                !string.IsNullOrEmpty(uri.UserInfo) ||
                    !(uri.Scheme == Uri.UriSchemeHttps ||
                        (_allowLocalTargets && uri.Scheme == Uri.UriSchemeHttp)))
            {
                throw new ArgumentException("De iCal/ICS-link kon niet worden gevonden.");
            }

            var addresses = await Dns.GetHostAddressesAsync(uri.Host, cancellationToken);

            if (addresses.Length == 0 ||
                addresses.Any(a => IsUnsafeAddress(a) && !(_allowLocalTargets && IPAddress.IsLoopback(a))))
            {
                throw new ArgumentException("De iCal/ICS-link kon niet worden gevonden.");
            }


            using var client = httpClientFactory.CreateClient("Ical");

            var content = await client.GetStringAsync(uri, cancellationToken);

            if (!content.Contains("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("De iCal/ICS-link kon niet worden gevonden.");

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
