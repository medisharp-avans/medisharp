using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Tests.PageModels;
using Server.Tests.PageModels.AppointmentPages;
using Server.Tests.PageModels.AuthPages;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;

namespace Server.Tests.Tests.EndToEnd
{
    /// <summary>
    /// End-to-end tests for AFS-04a – Afspraak annuleren.
    /// Test cases: "Testcases - AFS", section AFS-04a (TC-AFS-04a_x_y).
    /// The appointments are created relative to the current time, so the 24-hour rule is tested with the real clock.
    /// </summary>
    [TestClass]
    public class AFS_04a_Tests : EndToEndTestBase
    {
        private const string Jan = "Jan Jansen";
        private const string Piet = "Piet Pietersen";
        private const string DeVries = "Dr. De Vries";
        private const string Bakker = "Dr. Bakker";

        private const string JanEmail = "jan.jansen@test.nl";
        private const string DeVriesEmail = "devries@test.nl";
        private const string HuisartsEmail = "visser@test.nl";

        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        private static DateTime DutchNow => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone);

        /// <summary>Over drie dagen om 10:00: ruim op tijd om kosteloos te annuleren.</summary>
        private static DateTime InThreeDays => DutchNow.Date.AddDays(3).AddHours(10);

        /// <summary>Over ongeveer drie uur (hele minuten): binnen de 24-uursgrens.</summary>
        private static DateTime InThreeHours
        {
            get
            {
                var t = DutchNow.AddHours(3);
                return new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0);
            }
        }

        /// <summary>Gisteren om 10:00: een afspraak die al geweest is.</summary>
        private static DateTime Yesterday => DutchNow.Date.AddDays(-1).AddHours(10);

        protected override Func<DbContext, Task>? GetTestDataInitializer() => Afs04TestDataInitializer.SeedAsync;

        private AppointmentsOverviewPage OpenOverviewAs(string email)
        {
            new LoginPage(Driver).LoginAs(email);
            return new AppointmentsOverviewPage(Driver).Open();
        }

        private static async Task<string> StatusInDatabaseAsync(int id) =>
            (string)(await TestDatabase.QueryAsync("SELECT Status FROM Appointments WHERE Id = @id",
                new SqlParameter("@id", id))).Rows[0][0];

        private (long Status, string Body) CancelViaApi(int id, bool confirm = true) =>
            BrowserApi.PostWithResponse(Driver, $"api/appointments/{id}/cancel", new { confirmLateCancellation = confirm });

        // =========================================================
        // AC-AFS-04a_1 – Medewerker annuleert een afspraak
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-04a_1_1")]
        public async Task TC_AFS_04a_1_1_Medewerker_AnnuleertToekomstigeAfspraak_StatusGeannuleerdEnTijdslotVrij()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, InThreeDays);
            var overview = OpenOverviewAs(Afs04TestDataInitializer.EmployeeEmail);

            overview.StartCancel(id);
            Assert.IsFalse(overview.IsLateWarningShown, "Een medewerker hoort geen kostenwaarschuwing te zien.");
            overview.ConfirmCancel();

            Assert.AreEqual("De afspraak is geannuleerd.", overview.WaitForMessage());
            overview.WaitForStatus(id, "Geannuleerd");
            Assert.IsFalse(overview.HasCancelButton(id));
            Assert.AreEqual("Geannuleerd", await StatusInDatabaseAsync(id));

            // Het tijdslot is weer vrij: er kan opnieuw een afspraak op hetzelfde tijdstip komen.
            var newId = await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, InThreeDays);
            Assert.IsGreaterThan(0, newId);
        }

        [TestMethod, TestCategory("TC-AFS-04a_1_1")]
        public async Task TC_AFS_04a_1_1_NaAnnulering_ZienPatientEnSpecialistDeStatusGeannuleerd()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, InThreeDays);
            OpenOverviewAs(Afs04TestDataInitializer.EmployeeEmail).StartCancel(id).ConfirmCancel();

            Driver.Manage().Cookies.DeleteAllCookies();
            ((OpenQA.Selenium.IJavaScriptExecutor)Driver).ExecuteScript("sessionStorage.clear();");
            Assert.AreEqual("Geannuleerd", OpenOverviewAs(JanEmail).StatusOf(id));

            ((OpenQA.Selenium.IJavaScriptExecutor)Driver).ExecuteScript("sessionStorage.clear();");
            Assert.AreEqual("Geannuleerd", OpenOverviewAs(DeVriesEmail).StatusOf(id));
        }

        [TestMethod, TestCategory("TC-AFS-04a_1_3")]
        public async Task TC_AFS_04a_1_3_Huisarts_AnnuleertViaApi_WordtGeweigerd()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, InThreeDays);
            new LoginPage(Driver).LoginAs(HuisartsEmail);

            var (status, _) = CancelViaApi(id);

            Assert.AreEqual(403, status);
            Assert.AreEqual("Ingepland", await StatusInDatabaseAsync(id));
        }

        // =========================================================
        // AC-AFS-04a_2 – Afspraak in het verleden
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-04a_2_1")]
        public async Task TC_AFS_04a_2_1_AfspraakInHetVerleden_HeeftGeenAnnuleerknop()
        {
            var past = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Yesterday);
            var future = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, Bakker, InThreeDays);

            var overview = OpenOverviewAs(Afs04TestDataInitializer.EmployeeEmail);

            Assert.IsTrue(overview.HasRow(past));
            Assert.IsFalse(overview.HasCancelButton(past));
            Assert.IsTrue(overview.HasCancelButton(future));
        }

        [TestMethod, TestCategory("TC-AFS-04a_2_3")]
        public async Task TC_AFS_04a_2_3_AfspraakInHetVerleden_AnnulerenViaApi_WordtGeweigerd()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Yesterday);
            new LoginPage(Driver).LoginAs(Afs04TestDataInitializer.EmployeeEmail);

            var (status, _) = CancelViaApi(id);

            Assert.AreEqual(409, status);
            Assert.AreEqual("Ingepland", await StatusInDatabaseAsync(id));
        }

        // =========================================================
        // AC-AFS-04a_3 – Specialist annuleert eigen afspraken
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-04a_3_1")]
        public async Task TC_AFS_04a_3_1_Specialist_AnnuleertEigenAfspraakBinnen24Uur_ZonderKosten()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, InThreeHours);
            var overview = OpenOverviewAs(DeVriesEmail);

            overview.StartCancel(id);
            Assert.IsFalse(overview.IsLateWarningShown, "Een specialist betaalt geen annuleringskosten.");
            overview.ConfirmCancel();

            overview.WaitForStatus(id, "Geannuleerd");
            Assert.AreEqual("Geannuleerd", await StatusInDatabaseAsync(id));
        }

        [TestMethod, TestCategory("TC-AFS-04a_3_2")]
        public async Task TC_AFS_04a_3_2_Specialist_KanAfspraakVanAndereSpecialistNietZienOfAnnuleren()
        {
            var other = await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, Bakker, InThreeDays);
            var overview = OpenOverviewAs(DeVriesEmail);

            Assert.IsFalse(overview.HasRow(other));
            var (status, _) = CancelViaApi(other);

            // Same answer as for an id that does not exist, so ids cannot be tried out (CR 2.5).
            Assert.AreEqual(404, status);
            Assert.AreEqual("Ingepland", await StatusInDatabaseAsync(other));
        }

        // =========================================================
        // AC-AFS-04a_4 – Patiënt annuleert op tijd
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-04a_4_1")]
        public async Task TC_AFS_04a_4_1_Patient_AnnuleertRuimOpTijd_GeenWaarschuwingStatusGeannuleerd()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, InThreeDays);
            var overview = OpenOverviewAs(JanEmail);

            overview.StartCancel(id);
            Assert.IsFalse(overview.IsLateWarningShown);
            overview.ConfirmCancel();

            Assert.AreEqual("De afspraak is geannuleerd.", overview.WaitForMessage());
            overview.WaitForStatus(id, "Geannuleerd");
            Assert.AreEqual("Geannuleerd", await StatusInDatabaseAsync(id));
        }

        // =========================================================
        // AC-AFS-04a_5 – Patiënt annuleert binnen 24 uur
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-04a_5_1")]
        public async Task TC_AFS_04a_5_1_Patient_AnnuleertBinnen24Uur_ZietWaarschuwingEnStatusTeLaatGeannuleerd()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, InThreeHours);
            var overview = OpenOverviewAs(JanEmail);

            overview.StartCancel(id);
            Assert.IsTrue(overview.IsLateWarningShown, "De patiënt moet eerst gewaarschuwd worden voor de kosten.");
            overview.ConfirmCancel();

            StringAssert.Contains(overview.WaitForMessage(), "eigen rekening");
            overview.WaitForStatus(id, "Te laat geannuleerd");
            Assert.AreEqual("TeLaatGeannuleerd", await StatusInDatabaseAsync(id));
        }

        [TestMethod, TestCategory("TC-AFS-04a_5_2")]
        public async Task TC_AFS_04a_5_2_Patient_KiestTerugNaWaarschuwing_AfspraakBlijftGepland()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, InThreeHours);
            var overview = OpenOverviewAs(JanEmail);

            overview.StartCancel(id).GoBack();

            Assert.AreEqual("Gepland", overview.StatusOf(id));
            Assert.AreEqual("Ingepland", await StatusInDatabaseAsync(id));
        }

        [TestMethod, TestCategory("TC-AFS-04a_5_4")]
        public async Task TC_AFS_04a_5_4_Patient_AnnuleertBinnen24UurViaApiZonderBevestiging_NietsGewijzigd()
        {
            var id = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, InThreeHours);
            new LoginPage(Driver).LoginAs(JanEmail);

            var (status, body) = CancelViaApi(id, confirm: false);

            Assert.AreEqual(409, status);
            StringAssert.Contains(body, "requiresConfirmation");
            Assert.AreEqual("Ingepland", await StatusInDatabaseAsync(id));
        }

        // =========================================================
        // AC-AFS-04a_6 – Niet de afspraak van een ander
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-04a_6_1")]
        public async Task TC_AFS_04a_6_1_Patient_AnnuleertAfspraakVanAnderePatient_WordtGeweigerd()
        {
            var other = await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, Bakker, InThreeDays);
            var overview = OpenOverviewAs(JanEmail);

            Assert.IsFalse(overview.HasRow(other), "Een patiënt mag de afspraak van een ander niet zien.");
            var (status, _) = CancelViaApi(other);

            // Same answer as for an id that does not exist, so ids cannot be tried out (CR 2.5).
            Assert.AreEqual(404, status);
            Assert.AreEqual("Ingepland", await StatusInDatabaseAsync(other));
        }
    }
}
