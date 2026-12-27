using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Tests.PageModels;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.EndToEnd.Privacy
{
    /// <summary>
    /// PRI-02 (audit trail) door de echte client, API en testdatabase.
    /// De interceptor, de trigger en het zoeken zelf zijn per geval gedekt in Integration/AuditTrailTests;
    /// deze tests bewijzen dat het geheel werkt voor de systeembeheerder en dichtzit voor andere rollen.
    /// </summary>
    [TestClass]
    public class PRI_02_Tests : EndToEndTestBase
    {
        private const string Beheerder = "beheerder1@test.nl";
        private const string DeVriesEmail = "devries@test.nl";
        private const string VisserEmail = "visser@test.nl";
        private const string MedewerkerEmail = "medewerker.a@test.nl";
        private const string PatientEmail = "jan.jansen@test.nl";

        private const string DeVries = "Dr. De Vries";
        private const string Jan = "Jan Jansen";
        private const string Piet = "Piet Pietersen";

        private const string MsgEmpty = "Geen regels gevonden voor deze zoekopdracht.";

        /// <summary>Vaste momenten midden op de dag (UTC), zodat de lokale datum in elke tijdzone van Europa gelijk blijft.</summary>
        private static readonly DateTime Day1 = new(2026, 11, 2, 11, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Day2 = new(2026, 11, 3, 11, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Day3 = new(2026, 11, 4, 11, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Day4 = new(2026, 11, 5, 11, 0, 0, DateTimeKind.Utc);

        private static readonly TimeZoneInfo DutchTimeZone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        private int _janId;
        private int _pietId;

        protected override Func<DbContext, Task>? GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

        [TestInitialize]
        public async Task LookUpPatientsAsync()
        {
            _janId = await AfsAppointmentsQueries.PatientIdAsync(Jan);
            _pietId = await AfsAppointmentsQueries.PatientIdAsync(Piet);
        }

        // =========================================================
        // Helpers
        // =========================================================

        /// <summary>Vier regels van verschillende gebruikers, acties, patiënten en dagen.</summary>
        private async Task SeedLinesAsync()
        {
            await AuditTrailQueries.InsertAsync(DeVriesEmail, AuditAction.Toevoegen, "Appointment", Day1, "1", _janId);
            await AuditTrailQueries.InsertAsync(DeVriesEmail, AuditAction.Wijzigen, "Appointment", Day2, "1", _janId, "Gewijzigde velden: Status");
            await AuditTrailQueries.InsertAsync(VisserEmail, AuditAction.Inzien, "Patient", Day3, _pietId.ToString(), _pietId);
            await AuditTrailQueries.InsertAsync(MedewerkerEmail, AuditAction.Verwijderen, "Appointment", Day4, "2", _pietId);
        }

        private AuditTrailPage OpenAuditTrailAsAdmin()
        {
            new LoginPage(Driver).LoginAs(Beheerder);
            return new AuditTrailPage(Driver).Open();
        }

        /// <summary>De regels die niet van de beheerder zelf zijn (dus zonder de regels van het bekijken).</summary>
        private static List<AuditTrailPage.Row> OthersThanAdmin(IEnumerable<AuditTrailPage.Row> rows) =>
            rows.Where(r => !r.User.StartsWith(Beheerder)).ToList();

        // =========================================================
        // AC-PRI-02_1 – Elke actie op patiëntgegevens wordt vastgelegd en is terug te zien
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-02_1_1")]
        public async Task TC_PRI_02_1_1_SpecialistPlantAfspraak_BeheerderZietToevoegingInAuditTrail()
        {
            // Arrange: alleen Dr. De Vries is vrij, zodat de afspraak bij hem terechtkomt
            var windowStart = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date.AddDays(1);
            await AfsAppointmentsQueries.MakeOnlyAvailableAsync(DeVries, Specialism.KNO, windowStart, windowStart.AddDays(21));
            var slot = windowStart;
            while (slot.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) slot = slot.AddDays(1);
            slot = slot.AddHours(9);

            new LoginPage(Driver).LoginAs(DeVriesEmail);
            var plan = new PlanAppointmentPage(Driver).Open();
            plan.FillForm(Jan, slot).Submit();
            plan.WaitForMessage();
            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);
            new PortalHeader(Driver).Logout();

            var appointmentId = Convert.ToInt32((await TestDatabase.QueryAsync(
                "SELECT TOP 1 Id FROM Appointments WHERE PatientId = @p ORDER BY Id DESC",
                new SqlParameter("@p", _janId))).Rows[0][0]);

            // Act
            var page = OpenAuditTrailAsAdmin()
                .FilterUser(DeVriesEmail)
                .FilterAction(nameof(AuditAction.Toevoegen))
                .Search();

            // Assert: in de database
            var line = (await AuditTrailQueries.AllAsync()).SingleOrDefault(l =>
                l.Action == nameof(AuditAction.Toevoegen) && l.EntityType == "Appointment" && l.EntityId == appointmentId.ToString());
            Assert.IsNotNull(line, "Het toevoegen van de afspraak is niet vastgelegd.");
            Assert.AreEqual(DeVriesEmail, line.UserEmail);
            Assert.AreEqual(nameof(UserRole.Specialist), line.UserRole);
            Assert.AreEqual(_janId, line.PatientId);

            // Assert: op het scherm
            var row = page.ReadRows().SingleOrDefault(r => r.Entity == $"Appointment #{appointmentId}");
            Assert.IsNotNull(row, "De toevoeging staat niet in de audit trail. Regels: " + string.Join(" | ", page.ReadRows()));
            StringAssert.StartsWith(row.User, DeVriesEmail);
            Assert.AreEqual("Specialist", row.Role);
            Assert.AreEqual(nameof(AuditAction.Toevoegen), row.Action);
            Assert.AreEqual(_janId.ToString(), row.Patient);
            Assert.IsTrue(page.ReadRows().All(r => r.User.StartsWith(DeVriesEmail) && r.Action == nameof(AuditAction.Toevoegen)),
                "De filters op gebruiker en actie laten ook andere regels zien.");
        }

        [TestMethod, TestCategory("TC-PRI-02_1_2")]
        public async Task TC_PRI_02_1_2_Beheerder_OpentAuditTrail_ZietAlleRegelsNieuwsteEerstMetAlleGegevens()
        {
            // Arrange
            await SeedLinesAsync();
            var medewerkerId = await AuditTrailQueries.UserIdAsync(MedewerkerEmail);

            // Act
            var page = OpenAuditTrailAsAdmin();

            // Assert: nieuwste eerst, het eigen bekijken staat bovenaan (AC-PRI-02_3)
            var rows = page.ReadRows();
            StringAssert.StartsWith(rows[0].User, Beheerder);
            Assert.AreEqual(nameof(AuditAction.Inzien), rows[0].Action);
            CollectionAssert.AreEqual(
                new[] { "Verwijderen", "Inzien", "Wijzigen", "Toevoegen" },
                OthersThanAdmin(rows).Select(r => r.Action).ToArray());

            // Alle kolommen van één regel
            var deleted = OthersThanAdmin(rows)[0];
            Assert.AreEqual($"{MedewerkerEmail} (#{medewerkerId})", deleted.User);
            Assert.AreEqual("Ziekenhuismedewerker", deleted.Role);
            Assert.AreEqual("Appointment #2", deleted.Entity);
            Assert.AreEqual(_pietId.ToString(), deleted.Patient);
            Assert.IsFalse(string.IsNullOrWhiteSpace(deleted.Moment), "Het moment ontbreekt.");

            var changed = OthersThanAdmin(rows)[2];
            Assert.AreEqual("Gewijzigde velden: Status", changed.Details);
        }

        // =========================================================
        // AC-PRI-02_2 – Regels kunnen niet worden aangepast
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-02_2_1")]
        public async Task TC_PRI_02_2_1_Beheerder_OpentAuditTrail_RegelsZijnAlleenLezen()
        {
            // Arrange
            await SeedLinesAsync();
            var before = await AuditTrailQueries.AllAsync();

            // Act
            var page = OpenAuditTrailAsAdmin();

            // Assert: geen knoppen of velden om een regel te wijzigen of te verwijderen
            Assert.IsTrue(page.RowCount > 0);
            Assert.AreEqual(0, page.ControlsInRows, "Een regel in de audit trail heeft een knop, link of invoerveld.");

            // De bestaande regels zijn onveranderd; er is alleen het bekijken bijgekomen
            var after = await AuditTrailQueries.AllAsync();
            CollectionAssert.AreEqual(before, after.Take(before.Count).ToList());
            Assert.IsTrue(after.Skip(before.Count).All(l => l.UserEmail == Beheerder && l.Action == nameof(AuditAction.Inzien)));
        }

        // =========================================================
        // AC-PRI-02_3 – Het bekijken van de audit trail wordt ook vastgelegd
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-02_3_1")]
        public async Task TC_PRI_02_3_1_Beheerder_OpentAuditTrail_BekijkenIsVastgelegd()
        {
            // Arrange
            var adminId = await AuditTrailQueries.UserIdAsync(Beheerder);
            var start = DateTime.UtcNow.AddSeconds(-5);

            // Act
            var page = OpenAuditTrailAsAdmin();

            // Assert
            var view = (await AuditTrailQueries.AuditTrailViewsAsync()).Single();
            Assert.AreEqual(adminId, view.UserId);
            Assert.AreEqual(Beheerder, view.UserEmail);
            Assert.AreEqual(nameof(UserRole.Systeembeheerder), view.UserRole);
            Assert.AreEqual("Audit trail bekeken zonder filters (pagina 1)", view.Details);
            Assert.IsTrue(view.Timestamp >= start && view.Timestamp <= DateTime.UtcNow.AddSeconds(5),
                $"Moment {view.Timestamp:u} ligt niet rond het openen van de pagina.");

            // De beheerder ziet zijn eigen bekijken terug
            var row = page.ReadRows().Single(r => r.Entity == "AuditLog");
            Assert.AreEqual($"{Beheerder} (#{adminId})", row.User);
            Assert.AreEqual("Systeembeheerder", row.Role);
            Assert.AreEqual(nameof(AuditAction.Inzien), row.Action);
            Assert.AreEqual("AuditLog", row.Entity);
        }

        [TestMethod, TestCategory("TC-PRI-02_3_2")]
        public async Task TC_PRI_02_3_2_Beheerder_ZoektMetFilters_FiltersWordenVastgelegd()
        {
            // Arrange
            await SeedLinesAsync();
            var page = OpenAuditTrailAsAdmin();

            // Act
            page.FilterPatient("Piet").FilterAction(nameof(AuditAction.Verwijderen)).Search();

            // Assert
            var views = await AuditTrailQueries.AuditTrailViewsAsync();
            // The page searches by itself while the filters are filled in one by one, so there can be more than one search
            Assert.IsTrue(views.Count >= 2, "Zowel het openen als het zoeken moet zijn vastgelegd.");
            Assert.AreEqual("Filters: patiënt 'Piet', actie Verwijderen (pagina 1)", views[^1].Details);
        }

        // =========================================================
        // Zoeken en bladeren
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-02_5_1")]
        public async Task TC_PRI_02_5_1_Beheerder_FiltertOpActie_ZietAlleenDieActie()
        {
            await SeedLinesAsync();
            var page = OpenAuditTrailAsAdmin();

            page.FilterAction(nameof(AuditAction.Wijzigen)).Search();

            var row = page.ReadRows().Single();
            Assert.AreEqual(nameof(AuditAction.Wijzigen), row.Action);
            StringAssert.StartsWith(row.User, DeVriesEmail);
        }

        [TestMethod, TestCategory("TC-PRI-02_5_2")]
        public async Task TC_PRI_02_5_2_Beheerder_FiltertOpGebruiker_ZietAlleenRegelsVanDieGebruiker()
        {
            await SeedLinesAsync();
            var page = OpenAuditTrailAsAdmin();

            page.FilterUser("devries").Search();

            var rows = page.ReadRows();
            Assert.AreEqual(2, rows.Count);
            Assert.IsTrue(rows.All(r => r.User.StartsWith(DeVriesEmail)));
            CollectionAssert.AreEqual(new[] { "Wijzigen", "Toevoegen" }, rows.Select(r => r.Action).ToArray());
        }

        [TestMethod, TestCategory("TC-PRI-02_5_3")]
        public async Task TC_PRI_02_5_3_Beheerder_FiltertOpPatientnaam_ZietAlleenRegelsOverDiePatient()
        {
            await SeedLinesAsync();
            var page = OpenAuditTrailAsAdmin();

            page.FilterPatient(Piet).Search();

            var rows = page.ReadRows();
            Assert.AreEqual(2, rows.Count);
            Assert.IsTrue(rows.All(r => r.Patient == _pietId.ToString()));
        }

        [TestMethod, TestCategory("TC-PRI-02_5_4")]
        public async Task TC_PRI_02_5_4_Beheerder_FiltertOpPeriode_EinddatumTeltMee()
        {
            await SeedLinesAsync();
            var page = OpenAuditTrailAsAdmin();

            page.FilterPeriod(Day2.Date, Day3.Date).Search();

            // Day2 en Day3 vallen erin (tot en met), Day1 en Day4 en het bekijken van vandaag niet
            CollectionAssert.AreEqual(new[] { "Inzien", "Wijzigen" }, page.ReadRows().Select(r => r.Action).ToArray());
            Assert.IsTrue(page.ReadRows().All(r => !r.User.StartsWith(Beheerder)));
        }

        [TestMethod, TestCategory("TC-PRI-02_5_5")]
        public async Task TC_PRI_02_5_5_Beheerder_ZoektZonderResultaat_ZietMeldingGeenRegels()
        {
            await SeedLinesAsync();
            var page = OpenAuditTrailAsAdmin();

            page.FilterUser("niemand-bekend").Search();

            Assert.IsTrue(page.IsEmpty);
            Assert.IsFalse(page.HasTable);
            Assert.AreEqual(MsgEmpty, page.EmptyMessage);
        }

        [TestMethod, TestCategory("TC-PRI-02_5_6")]
        public async Task TC_PRI_02_5_6_Beheerder_BladertDoorMeerDan20Regels_ZietTweedePagina()
        {
            // Arrange: 60 regels, plus het bekijken = meer dan twee pagina's van 20 (de pagina toont 20 regels per pagina)
            const int pageSize = 20;
            for (var i = 0; i < 60; i++)
                await AuditTrailQueries.InsertAsync(DeVriesEmail, AuditAction.Inzien, "Patient", Day1.AddMinutes(i), _janId.ToString(), _janId);

            // Act + Assert: eerste pagina
            var page = OpenAuditTrailAsAdmin();
            var (current, pages, total) = page.Paging;
            Assert.AreEqual(1, current);
            Assert.AreEqual((int)Math.Ceiling(total / (double)pageSize), pages);
            Assert.AreEqual((await AuditTrailQueries.AllAsync()).Count, total);
            Assert.AreEqual(pageSize, page.RowCount);
            Assert.IsFalse(page.IsPreviousEnabled);
            Assert.IsTrue(page.IsNextEnabled);

            // Act + Assert: tweede pagina (dat bladeren is zelf ook weer een regel)
            page.NextPage();
            (current, pages, total) = page.Paging;
            Assert.AreEqual(2, current);
            Assert.AreEqual((await AuditTrailQueries.AllAsync()).Count, total);
            Assert.AreEqual(pageSize, page.RowCount);
            Assert.IsTrue(page.IsPreviousEnabled);
            Assert.IsTrue(page.IsNextEnabled);

            // Terug naar de eerste pagina
            page.PreviousPage();
            Assert.AreEqual(1, page.Paging.Page);
            Assert.AreEqual(pageSize, page.RowCount);
        }

        // =========================================================
        // AC-PRI-02_4 – Alleen de systeembeheerder heeft toegang
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-02_4_1")]
        public void TC_PRI_02_4_1_Beheerder_ZietMenuItemEnOpentAuditTrail()
        {
            // Arrange
            new LoginPage(Driver).LoginAs(Beheerder);
            var menu = new PortalNavigation(Driver);

            // Act
            Assert.IsTrue(menu.HasAuditTrailLink(), "De systeembeheerder ziet 'Audit trail' niet in het menu.");
            menu.GoToAuditTrail();

            // Assert
            Driver.WaitForUrl("/audit-trail");
            var page = new AuditTrailPage(Driver).WaitUntilLoaded();
            Assert.IsTrue(page.HasTable);
        }

        [TestMethod, TestCategory("TC-PRI-02_4_2")]
        [DataRow(DeVriesEmail, DisplayName = "Specialist")]
        [DataRow(VisserEmail, DisplayName = "Huisarts")]
        [DataRow(MedewerkerEmail, DisplayName = "Ziekenhuismedewerker")]
        [DataRow(PatientEmail, DisplayName = "Patiënt")]
        public async Task TC_PRI_02_4_2_AndereRol_OpentAuditTrail_KrijgtGeenToegang(string email)
        {
            // Arrange
            await SeedLinesAsync();
            new LoginPage(Driver).LoginAs(email);

            // Act + Assert: geen menu-item
            Assert.IsFalse(new PortalNavigation(Driver).HasAuditTrailLink(), $"{email} ziet 'Audit trail' in het menu.");

            // Act + Assert: de URL direct openen geeft 403
            new AuditTrailPage(Driver).Navigate("audit-trail");
            Driver.WaitForUrl("/403");
            Assert.IsFalse(Driver.FindElements(OpenQA.Selenium.By.CssSelector("[data-testid='audit-table']")).Any(),
                "De audit trail is zichtbaar voor een andere rol.");

            // Er is niets opgehaald, dus ook geen bekijken vastgelegd
            Assert.AreEqual(0, (await AuditTrailQueries.AuditTrailViewsAsync()).Count);
        }

        [TestMethod, TestCategory("TC-PRI-02_4_3")]
        public async Task TC_PRI_02_4_3_NietIngelogd_OpentAuditTrail_GaatNaarInloggen()
        {
            // Act
            new AuditTrailPage(Driver).Navigate("audit-trail");

            // Assert
            Driver.WaitForUrl("/login");
            StringAssert.Contains(Uri.UnescapeDataString(Driver.Url), "redirect=/audit-trail");
            Assert.AreEqual(0, (await AuditTrailQueries.AuditTrailViewsAsync()).Count);
        }
    }
}
