using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Hosting;
using Moq;
using Server.Models;
using Server.Repositories.InterFaces;
using Server.Services;
using System.Globalization;
using System.Net;

namespace Server.Tests.Tests.Unit
{
    /// <summary>Stuurt elk HTTP-verzoek naar een vaste reactie en onthoudt welke URL's zijn opgevraagd.</summary>
    internal sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Responder { get; set; } =
            _ => new HttpResponseMessage(HttpStatusCode.NotFound);

        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(Responder(request));
        }
    }

    /// <summary>
    /// Unit-tests van CalendarSyncService: repositories en HTTP zijn gemockt,
    /// de versleuteling is de echte (in-memory) DataProtection.
    /// </summary>
    [TestClass]
    public class CalendarSyncServiceTests
    {
        private const int SpecialistId = 7;

        // IP-literal (TEST-NET-3): geen DNS-lookup nodig, dus de tests werken ook zonder internet.
        private const string FeedUrl = "https://203.0.113.10/feed.ics";

        private Mock<ICalendarConnectionRepository> _connections = null!;
        private Mock<ICalendarEventRepository> _events = null!;
        private Mock<IHttpClientFactory> _httpFactory = null!;
        private StubHttpMessageHandler _http = null!;
        private IDataProtectionProvider _provider = null!;
        private IDataProtector _protector = null!;
        private CalendarSyncService _service = null!;

        // Wat de service aan de repositories heeft doorgegeven
        private string? _savedEncryptedUrl;
        private Dictionary<string, ExternalCalendarEvent>? _syncedEvents;
        private DateTime _syncedFrom;
        private DateTime _syncedTo;

        private static IHostEnvironment Env(string name) =>
            Mock.Of<IHostEnvironment>(e => e.EnvironmentName == name);

        private CalendarSyncService CreateService(string environment = "Production") =>
            new(
                _httpFactory.Object,
                new EncryptionService(_provider),
                _connections.Object,
                _events.Object,
                Env(environment));

        [TestInitialize]
        public void Setup()
        {
            _connections = new Mock<ICalendarConnectionRepository>();
            _events = new Mock<ICalendarEventRepository>();
            _httpFactory = new Mock<IHttpClientFactory>();
            _http = new StubHttpMessageHandler();
            _provider = new EphemeralDataProtectionProvider();
            _protector = _provider.CreateProtector("UserIcalUrls");

            _savedEncryptedUrl = null;
            _syncedEvents = null;

            _httpFactory
                .Setup(f => f.CreateClient(It.IsAny<string>()))
                .Returns(() => new HttpClient(_http, disposeHandler: false));

            var specialist = new Specialist
            {
                Id = SpecialistId
            };

            _connections
                .Setup(c => c.GetConnectionUser(It.IsAny<int>()))
                .ReturnsAsync(specialist);

            _connections
                .Setup(c => c.UpdateUserCalendarConnection(It.IsAny<Specialist>(), It.IsAny<string>()))
                .ReturnsAsync((Specialist existing, string url) =>
                {
                    _savedEncryptedUrl = url;
                    existing.EncryptedIcalUrl = url;
                    return existing;
                });

            _events
                .Setup(e => e.SyncEventsAsync(
                    It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(),
                    It.IsAny<Dictionary<string, ExternalCalendarEvent>>(), It.IsAny<Specialist>(),
                    It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()))
                .Callback<int, DateTime, DateTime, Dictionary<string, ExternalCalendarEvent>, Specialist, DateTime?, CancellationToken>(
                    (_, from, to, events, _, _, _) =>
                    {
                        _syncedFrom = from;
                        _syncedTo = to;
                        _syncedEvents = events;
                    })
                .Returns(Task.CompletedTask);

            _service = CreateService();
        }

        // =========================================================
        // Helpers
        // =========================================================

        private static string Utc(DateTime d) => d.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

        private static string VEvent(string uid, DateTime startUtc, string? summary = "Privé", string? rrule = null) =>
            string.Join("\r\n", new[]
            {
                "BEGIN:VEVENT",
                $"UID:{uid}",
                $"DTSTAMP:{Utc(DateTime.UtcNow)}",
                $"DTSTART:{Utc(startUtc)}",
                $"DTEND:{Utc(startUtc.AddHours(1))}",
                summary is null ? null : $"SUMMARY:{summary}",
                rrule is null ? null : $"RRULE:{rrule}",
                "END:VEVENT"
            }.Where(l => l is not null)) + "\r\n";

        private static string Ics(params string[] events) =>
            "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Test//NL\r\n" + string.Concat(events) + "END:VCALENDAR\r\n";

        private void ServeIcs(string ics) =>
            _http.Responder = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(ics) };

        private Specialist ConnectionTo(string url) => new()
        {
            Id = SpecialistId,
            EncryptedIcalUrl = _protector.Protect(url)
        };

        private static DateTime InTwoDays => DateTime.UtcNow.Date.AddDays(2).AddHours(9);

        private static string PublishedAvailability(DateTime start, DateTime end, string entries = "") =>
            $"BEGIN:VFREEBUSY\r\nUID:published-test-window\r\nDTSTAMP:{Utc(start)}\r\n" +
            $"DTSTART:{Utc(start)}\r\nDTEND:{Utc(end)}\r\n{entries}END:VFREEBUSY\r\n";

        [TestMethod]
        public async Task SyncConfirmedRangeAsync_UsesPublishedCoverageAndBusyPeriods()
        {
            var from = DateTime.UtcNow.Date.AddMonths(7).AddHours(8);
            var busyUntil = from.AddHours(1);
            ServeIcs(Ics(PublishedAvailability(from, from.AddDays(2),
                $"FREEBUSY:{Utc(from)}/{Utc(busyUntil)}\r\nFREEBUSY;FBTYPE=FREE:{Utc(busyUntil)}/PT1H\r\n")));
            var connection = ConnectionTo(FeedUrl);

            var busy = await _service.SyncConfirmedRangeAsync(connection, from, from.AddDays(1),
                CancellationToken.None);
            Assert.IsTrue(busy);
            var stored = _syncedEvents!.Values.Single();
            Assert.AreEqual((from, busyUntil), (stored.StartUtc, stored.EndUtc));
            _events.Verify(e => e.SyncEventsAsync(SpecialistId, from, from.AddDays(1),
                It.IsAny<Dictionary<string, ExternalCalendarEvent>>(), connection, null, CancellationToken.None), Times.Once);

            Assert.IsTrue(await _service.SyncConfirmedRangeAsync(connection, from.AddDays(1), from.AddDays(2),
                CancellationToken.None));
            Assert.IsEmpty(_syncedEvents!);
        }

        [TestMethod]
        public async Task SyncUserEventsAsync_StoresBusyPeriodsInTheRegularCache()
        {
            var start = InTwoDays;
            ServeIcs(Ics(PublishedAvailability(start.AddMonths(-2), start.AddMonths(7),
                $"FREEBUSY:{Utc(start)}/PT1H\r\n")));

            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl));

            var stored = _syncedEvents!.Values.Single();
            Assert.AreEqual(start, stored.StartUtc);
            Assert.AreEqual(start.AddHours(1), stored.EndUtc);
        }

        [TestMethod]
        [DataRow("events-only")]
        [DataRow("partial-coverage")]
        [DataRow("provider-error")]
        public async Task SyncConfirmedRangeAsync_UnverifiedPeriodReturnsNoAvailability(string scenario)
        {
            var from = DateTime.UtcNow.Date.AddMonths(7);
            switch (scenario)
            {
                case "events-only":
                    ServeIcs(Ics(VEvent("future-event", from.AddHours(9))));
                    break;
                case "partial-coverage":
                    ServeIcs(Ics(PublishedAvailability(from, from.AddHours(12))));
                    break;
                case "provider-error":
                    _http.Responder = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
                    break;
            }

            var busy = await _service.SyncConfirmedRangeAsync(ConnectionTo(FeedUrl), from, from.AddDays(1),
                CancellationToken.None);

            Assert.IsFalse(busy);
            Assert.IsNull(_syncedEvents);
        }

        // =========================================================
        // SaveAndSyncUrlAsync – validatie
        // =========================================================

        [TestMethod]
        [DataRow("ftp://example.com/agenda.ics", DisplayName = "ftp")]
        [DataRow("file:///c:/agenda.ics", DisplayName = "file")]
        [DataRow("geen-link", DisplayName = "geen URL")]
        [DataRow("", DisplayName = "leeg")]
        public async Task SaveAndSyncUrlAsync_OngeldigeUrl_GooitArgumentExceptionEnSlaatNietsOp(string url)
        {
            // Act
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.SaveAndSyncUrlAsync(SpecialistId, url));

            // Assert
            Assert.AreEqual(0, _http.Requests.Count, "Er mag niets opgehaald worden bij een ongeldige URL.");
            _connections.Verify(c => c.UpdateUserCalendarConnection(It.IsAny<Specialist>(), It.IsAny<string>()), Times.Never);
            _events.Verify(e => e.SyncEventsAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<Dictionary<string, ExternalCalendarEvent>>(), It.IsAny<Specialist>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [TestMethod]
        public async Task SaveAndSyncUrlAsync_ServerGeeft404_GooitArgumentExceptionEnSlaatNietsOp()
        {
            // Arrange
            _http.Responder = _ => new HttpResponseMessage(HttpStatusCode.NotFound);

            // Act
            var exception = await Assert.ThrowsExactlyAsync<ArgumentException>(
                () => _service.SaveAndSyncUrlAsync(SpecialistId, FeedUrl));

            // Assert
            Assert.IsInstanceOfType<HttpRequestException>(exception.InnerException);
            _connections.Verify(c => c.UpdateUserCalendarConnection(It.IsAny<Specialist>(), It.IsAny<string>()), Times.Never);
        }

        [TestMethod]
        public async Task SaveAndSyncUrlAsync_ResponseIsGeenAgenda_GooitArgumentExceptionEnSlaatNietsOp()
        {
            // Arrange
            _http.Responder = _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>Geen agenda</html>") };

            // Act
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => _service.SaveAndSyncUrlAsync(SpecialistId, FeedUrl));

            // Assert
            _connections.Verify(c => c.UpdateUserCalendarConnection(It.IsAny<Specialist>(), It.IsAny<string>()), Times.Never);
            _events.Verify(e => e.SyncEventsAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<Dictionary<string, ExternalCalendarEvent>>(), It.IsAny<Specialist>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        // =========================================================
        // SaveAndSyncUrlAsync – opslaan en synchroniseren
        // =========================================================

        [TestMethod]
        public async Task SaveAndSyncUrlAsync_WebcalUrlMetSpaties_WordtHttpsEnVersleuteldOpgeslagen()
        {
            // Arrange
            ServeIcs(Ics(VEvent("abc", InTwoDays)));

            // Act
            await _service.SaveAndSyncUrlAsync(SpecialistId, "  webcal://203.0.113.10/feed.ics  ");

            // Assert
            Assert.AreEqual(new Uri(FeedUrl), _http.Requests.Single());

            Assert.IsNotNull(_savedEncryptedUrl);
            Assert.AreNotEqual(FeedUrl, _savedEncryptedUrl, "De URL mag niet leesbaar worden opgeslagen.");
            Assert.AreEqual(FeedUrl, _protector.Unprotect(_savedEncryptedUrl));
        }

        [TestMethod]
        public async Task SaveAndSyncUrlAsync_BestaandeKoppeling_WordtHergebruiktInPlaatsVanEenNieuweAan()
        {
            // Arrange
            ServeIcs(Ics(VEvent("abc", InTwoDays)));
            var existing = ConnectionTo("https://oud.example.com/feed.ics");
            _connections.Setup(c => c.GetConnectionUser(SpecialistId)).ReturnsAsync(existing);

            // Act
            await _service.SaveAndSyncUrlAsync(SpecialistId, FeedUrl);

            // Assert
            _connections.Verify(c => c.UpdateUserCalendarConnection(existing, It.IsAny<string>()), Times.Once);
        }

        [TestMethod]
        public async Task SaveAndSyncUrlAsync_GeldigeAgenda_SynchroniseertMetDeAlGedownloadeInhoud()
        {
            // Arrange
            ServeIcs(Ics(VEvent("abc", InTwoDays)));

            // Act
            await _service.SaveAndSyncUrlAsync(SpecialistId, FeedUrl);

            // Assert
            Assert.AreEqual(1, _http.Requests.Count, "De agenda moet maar één keer opgehaald worden.");
            Assert.IsNotNull(_syncedEvents);
            Assert.AreEqual(1, _syncedEvents.Count);
        }

        // =========================================================
        // Omgeving: lokale doelen alleen in Development/Testing
        // =========================================================

        [TestMethod]
        [DataRow("http://127.0.0.1/feed.ics", DisplayName = "http loopback")]
        [DataRow("https://127.0.0.1/feed.ics", DisplayName = "https loopback")]
        [DataRow("http://[::1]/feed.ics", DisplayName = "http IPv6 loopback")]
        [DataRow("https://10.0.0.1/feed.ics", DisplayName = "privé 10.x")]
        [DataRow("https://192.168.1.1/feed.ics", DisplayName = "privé 192.168.x")]
        [DataRow("https://169.254.169.254/latest/meta-data", DisplayName = "cloud metadata")]
        [DataRow("http://203.0.113.10/feed.ics", DisplayName = "http naar publiek IP")]
        [DataRow("https://gebruiker:wachtwoord@203.0.113.10/feed.ics", DisplayName = "userinfo")]
        public async Task SaveAndSyncUrlAsync_InProductie_WeigertLokaleEnOnveiligeDoelen(string url)
        {
            // Arrange
            var service = CreateService("Production");

            // Act
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.SaveAndSyncUrlAsync(SpecialistId, url));

            // Assert
            Assert.AreEqual(0, _http.Requests.Count, "Er mag niets opgehaald worden.");
            _connections.Verify(c => c.UpdateUserCalendarConnection(It.IsAny<Specialist>(), It.IsAny<string>()), Times.Never);
        }

        [TestMethod]
        [DataRow("Development")]
        [DataRow("Testing")]
        public async Task SaveAndSyncUrlAsync_InDevelopmentOfTesting_StaatHttpLoopbackToe(string environment)
        {
            // Arrange
            ServeIcs(Ics(VEvent("abc", InTwoDays)));
            var service = CreateService(environment);

            // Act
            await service.SaveAndSyncUrlAsync(SpecialistId, "http://127.0.0.1:5000/feed.ics");

            // Assert
            Assert.AreEqual(new Uri("http://127.0.0.1:5000/feed.ics"), _http.Requests.Single());
            _connections.Verify(c => c.UpdateUserCalendarConnection(It.IsAny<Specialist>(), It.IsAny<string>()), Times.Once);
        }

        [TestMethod]
        [DataRow("https://10.0.0.1/feed.ics")]
        [DataRow("https://192.168.1.1/feed.ics")]
        [DataRow("https://169.254.169.254/latest/meta-data")]
        public async Task SaveAndSyncUrlAsync_InDevelopment_WeigertNogSteedsPriveRanges(string url)
        {
            // Arrange
            var service = CreateService("Development");

            // Act
            await Assert.ThrowsExactlyAsync<ArgumentException>(() => service.SaveAndSyncUrlAsync(SpecialistId, url));

            // Assert
            Assert.AreEqual(0, _http.Requests.Count);
        }

        [TestMethod]
        [DataRow("Staging")]
        [DataRow("Production")]
        public async Task SaveAndSyncUrlAsync_InStagingOfProductie_WeigertHttpLoopback(string environment)
        {
            // Arrange
            var service = CreateService(environment);

            // Act
            await Assert.ThrowsExactlyAsync<ArgumentException>(
                () => service.SaveAndSyncUrlAsync(SpecialistId, "http://127.0.0.1/feed.ics"));

            // Assert
            Assert.AreEqual(0, _http.Requests.Count);
        }

        // =========================================================
        // SyncUserEventsAsync – vertalen van de agenda
        // =========================================================

        [TestMethod]
        public async Task SyncUserEventsAsync_EventInVenster_WordtDoorgegevenMetJuisteVelden()
        {
            // Arrange
            var start = InTwoDays;
            var ics = Ics(VEvent("abc-1", start, summary: "Tandarts"));

            // Act
            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl), ics);

            // Assert
            Assert.IsNotNull(_syncedEvents);
            var item = _syncedEvents.Values.Single();
            Assert.IsTrue(item.ExternalUid.StartsWith("abc-1_"), item.ExternalUid);
            Assert.AreEqual(SpecialistId, item.SpecialistId);
            Assert.AreEqual("Tandarts", item.Title);
            Assert.AreEqual(start, item.StartUtc);
            Assert.AreEqual(start.AddHours(1), item.EndUtc);
            Assert.IsFalse(item.IsAllDay);
        }

        [TestMethod]
        public async Task SyncUserEventsAsync_EventZonderSamenvatting_KrijgtTitelBezet()
        {
            // Arrange
            var ics = Ics(VEvent("abc-1", InTwoDays, summary: null));

            // Act
            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl), ics);

            // Assert
            Assert.AreEqual("Bezet", _syncedEvents!.Values.Single().Title);
        }

        [TestMethod]
        public async Task SyncUserEventsAsync_WekelijksHerhalendEvent_GeeftEenUniekItemPerHerhaling()
        {
            // Arrange
            var start = InTwoDays;
            var ics = Ics(VEvent("wekelijks", start, rrule: "FREQ=WEEKLY;COUNT=3"));

            // Act
            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl), ics);

            // Assert
            Assert.AreEqual(3, _syncedEvents!.Count);
            var starts = _syncedEvents.Values.Select(e => e.StartUtc).OrderBy(s => s).ToArray();
            CollectionAssert.AreEqual(new[] { start, start.AddDays(7), start.AddDays(14) }, starts);
        }

        [TestMethod]
        public async Task SyncUserEventsAsync_EventsBuitenHetVenster_WordenGenegeerd()
        {
            // Arrange: ruim een maand geleden, ruim zes maanden vooruit, en één binnen het venster
            var ics = Ics(
                VEvent("oud", DateTime.UtcNow.AddMonths(-3)),
                VEvent("binnen", InTwoDays),
                VEvent("te-ver", DateTime.UtcNow.AddMonths(8)));

            // Act
            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl), ics);

            // Assert
            var item = _syncedEvents!.Values.Single();
            Assert.IsTrue(item.ExternalUid.StartsWith("binnen_"), item.ExternalUid);
        }

        [TestMethod]
        public async Task SyncUserEventsAsync_HeleDagEvent_IsMarkeerdAlsHeleDag()
        {
            // Arrange
            var day = InTwoDays.Date;
            var ics = Ics(string.Join("\r\n",
                "BEGIN:VEVENT",
                "UID:vakantie",
                $"DTSTAMP:{Utc(DateTime.UtcNow)}",
                $"DTSTART;VALUE=DATE:{day:yyyyMMdd}",
                $"DTEND;VALUE=DATE:{day.AddDays(1):yyyyMMdd}",
                "SUMMARY:Vakantie",
                "END:VEVENT") + "\r\n");

            // Act
            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl), ics);

            // Assert
            Assert.IsTrue(_syncedEvents!.Values.Single().IsAllDay);
        }

        [TestMethod]
        public async Task SyncUserEventsAsync_LegeAgenda_GeeftLegeFeedDoorZodatOudeItemsWordenVerwijderd()
        {
            // Act
            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl), Ics());

            // Assert
            Assert.IsNotNull(_syncedEvents, "Ook een lege agenda moet gesynchroniseerd worden.");
            Assert.AreEqual(0, _syncedEvents.Count);
        }

        [TestMethod]
        public async Task SyncUserEventsAsync_GebruiktVensterVanEenMaandTerugTotZesMaandVooruit()
        {
            // Act
            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl), Ics());

            // Assert
            var expectedFrom = DateTime.UtcNow.AddMonths(-1);
            var expectedTo = DateTime.UtcNow.AddMonths(6);
            Assert.IsTrue(Math.Abs((_syncedFrom - expectedFrom).TotalMinutes) < 1, _syncedFrom.ToString("O"));
            Assert.IsTrue(Math.Abs((_syncedTo - expectedTo).TotalMinutes) < 1, _syncedTo.ToString("O"));
        }

        // =========================================================
        // SyncUserEventsAsync – ophalen van de agenda
        // =========================================================

        [TestMethod]
        public async Task SyncUserEventsAsync_ZonderVoorgeladenAgenda_HaaltDeOntsleuteldeUrlOp()
        {
            // Arrange
            ServeIcs(Ics(VEvent("abc", InTwoDays)));

            // Act
            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl));

            // Assert
            Assert.AreEqual(new Uri(FeedUrl), _http.Requests.Single());
            Assert.AreEqual(1, _syncedEvents!.Count);
        }

        [TestMethod]
        public async Task SyncUserEventsAsync_MetVoorgeladenAgenda_DoetGeenHttpVerzoek()
        {
            // Act
            await _service.SyncUserEventsAsync(ConnectionTo(FeedUrl), Ics(VEvent("abc", InTwoDays)));

            // Assert
            Assert.AreEqual(0, _http.Requests.Count);
        }

        [TestMethod]
        public async Task SyncUserEventsAsync_AgendaNietBereikbaar_GooitFoutEnRaaktDeDatabaseNiet()
        {
            // Arrange: een tijdelijk offline agenda mag de bestaande items niet wissen
            _http.Responder = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

            // Act
            await Assert.ThrowsExactlyAsync<HttpRequestException>(
                () => _service.SyncUserEventsAsync(ConnectionTo(FeedUrl)));

            // Assert
            _events.Verify(e => e.SyncEventsAsync(It.IsAny<int>(), It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<Dictionary<string, ExternalCalendarEvent>>(), It.IsAny<Specialist>(), It.IsAny<DateTime?>(), It.IsAny<CancellationToken>()), Times.Never);
        }
    }
}
