
using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Models.Enums;
using Server.Tests.PageModels;
using Server.Tests.PageModels.AppointmentPages;
using Server.Tests.PageModels.AuthPages;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.EndToEnd
{
    [TestClass]
    public class AFS_03_Tests : EndToEndTestBase
    {
        private const string DeVries = "Dr. De Vries";
        private const string Bakker = "Dr. Bakker";
        private const string Jan = "Jan Jansen";
        private const string Piet = "Piet Pietersen";
        private const string Anna = "Anna de Boer";

        private static readonly TimeZoneInfo DutchTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

        private static DateTime WindowStart =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, DutchTimeZone).Date.AddDays(1);

        private static DateTime WindowEnd =>
            WindowStart.AddDays(21);

        private static DateTime FirstSlot
        {
            get
            {
                var day = WindowStart;

                while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                {
                    day = day.AddDays(1);
                }

                return day.AddHours(9);
            }
        }

        private static DateTime NextWorkdaySlot(DateTime currentSlot)
        {
            var day = currentSlot.Date.AddDays(1);

            while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                day = day.AddDays(1);
            }

            return day.AddHours(9);
        }

        // =========================================================
        // Helpers
        // =========================================================

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestInitialize]
        public async Task ArrangeTestDataAsync()
        {
            await AfsAppointmentsQueries.MakeOnlyAvailableAsync(
                DeVries,
                Specialism.KNO,
                WindowStart,
                WindowEnd);
        }

        private static void LoginAs(IWebDriver driver, string email)
        {
            new LoginPage(driver).LoginAs(email);
        }

        private static Task<PlanAppointmentPage> OpenPlanningAsync(
            IWebDriver driver,
            string specialistEmail)
        {
            LoginAs(driver, specialistEmail);

            var plan = new PlanAppointmentPage(driver).Open();

            return Task.FromResult(plan);
        }

        private static void Book(
            PlanAppointmentPage plan,
            string patient,
            DateTime? startTime = null)
        {
            plan.FillForm(patient, startTime ?? FirstSlot);

            plan.Submit();
            plan.WaitForMessage();
        }

        /// <summary>
        /// Maakt via het handmatige endpoint een afspraak aan.
        /// De specialist wordt bepaald aan de hand van de ingelogde gebruiker.
        /// De eindtijd wordt door de backend berekend.
        /// </summary>
        private static async Task<(long Status, string Body)> PostAsync(
            IWebDriver driver,
            string patient,
            DateTime? startTime = null)
        {
            var patientId = await AfsAppointmentsQueries.PatientIdAsync(patient);

            return BrowserApi.PostWithResponse(
                driver,
                "/api/appointments/manual",
                new
                {
                    patientId,
                    startTime = startTime ?? FirstSlot,
                    reason = "Testafspraak",
                    questionnaire = "",
                    urgency = (int)ReferralUrgency.Regulier,
                    treatmentCode = "KNO002"
                });
        }

        // =========================================================
        // AC-AFS-03_1 – Specialist plant een handmatige afspraak
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-03_1_1")]
        public async Task TC_AFS_03_1_1_Medewerker_PlantAfspraak_AfspraakEnVerwijzingZijnOpgeslagen()
        {
            var referralsBefore =
                await AfsAppointmentsQueries.CountReferralsOfPatientAsync(Jan);

            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Book(plan, Jan);

            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);
            Assert.IsTrue(plan.IsCreatedScreenShown);
            Assert.IsFalse(plan.IsStepFormShown);
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsOfPatientAsync(Jan));
            Assert.AreEqual(referralsBefore + 1, await AfsAppointmentsQueries.CountReferralsOfPatientAsync(Jan));
            Assert.AreEqual("Ingepland", (await AfsAppointmentsQueries.AppointmentReferralAsync(DeVries, FirstSlot)).Status);
        }

        [TestMethod, TestCategory("TC-AFS-03_1_2")]
        public async Task TC_AFS_03_1_2_Medewerker_KiestTijdstipDirectNaBestaandeAfspraak_WordtOpgeslagen()
        {
            var secondSlot = FirstSlot.AddHours(1);

            await AfsAppointmentsQueries.CreateAppointmentAsync(
                Piet, DeVries, FirstSlot);

            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Book(plan, Jan, secondSlot);

            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, secondSlot));
        }

        [TestMethod, TestCategory("TC-AFS-03_1_3")]
        public async Task TC_AFS_03_1_3_Huisarts_KanGeenAfspraakPlannen_BackendWeigert()
        {
            var referralsBefore = await AfsAppointmentsQueries.CountReferralsAsync();

            LoginAs(Driver, "visser@test.nl");

            var patientId = await AfsAppointmentsQueries.PatientIdAsync(Jan);

            var response = BrowserApi.PostWithResponse(
                Driver,
                "/api/appointments/manual",
                new
                {
                    patientId,
                    startTime = FirstSlot,
                    reason = "Testafspraak",
                    questionnaire = "",
                    urgency = (int)ReferralUrgency.Regulier,
                    treatmentCode = "KNO002"
                });

            Assert.AreEqual(
                403,
                response.Status,
                $"Verwacht 403 Forbidden, kreeg {response.Status}.\n" +
                $"Backend response: {response.Body}");

            Assert.AreEqual(0, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot));
            Assert.AreEqual(referralsBefore, await AfsAppointmentsQueries.CountReferralsAsync());
        }

        // =========================================================
        // AC-AFS-03_2 – Automatisch aanmaken van een verwijzing
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-03_2_1")]
        public async Task TC_AFS_03_2_1_Medewerker_PlantZonderBestaandeVerwijzing_VerwijzingWordtAangemaakt()
        {
            Assert.AreEqual(0, await AfsAppointmentsQueries.CountReferralsOfPatientAsync(Piet));

            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Book(plan, Piet);

            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsOfPatientAsync(Piet));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountReferralsOfPatientAsync(Piet));

            var referral = await AfsAppointmentsQueries.AppointmentReferralAsync(DeVries, FirstSlot);

            Assert.AreEqual("Ingepland", referral.Status);
            Assert.AreEqual((int)Specialism.KNO, referral.Specialism);
            Assert.AreEqual("KNO002", referral.TreatmentCode);
        }

        [TestMethod, TestCategory("TC-AFS-03_2_2")]
        public async Task TC_AFS_03_2_2_Medewerker_PlantVervolgafspraak_KrijgtEigenVerwijzing()
        {
            var earlier = FirstSlot.AddDays(-7);

            await AfsAppointmentsQueries.CreateAppointmentAsync(
                Jan, DeVries, earlier);

            var referralsBefore =
                await AfsAppointmentsQueries.CountReferralsOfPatientAsync(Jan);

            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Book(plan, Jan);

            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);
            Assert.AreEqual(2, await AfsAppointmentsQueries.CountAppointmentsOfPatientAsync(Jan));
            Assert.AreEqual(referralsBefore + 1, await AfsAppointmentsQueries.CountReferralsOfPatientAsync(Jan));
            Assert.AreEqual("Ingepland", (await AfsAppointmentsQueries.AppointmentReferralAsync(DeVries, earlier)).Status);
            Assert.AreEqual("Ingepland", (await AfsAppointmentsQueries.AppointmentReferralAsync(DeVries, FirstSlot)).Status);
        }

        [TestMethod, TestCategory("TC-AFS-03_2_3")]
        public async Task TC_AFS_03_2_3_Backend_AccepteertAfspraakZonderVerwijzingEnMaaktErEenAan()
        {
            LoginAs(Driver, "devries@test.nl");

            var response = await PostAsync(Driver, Piet);

            Assert.IsTrue(
                response.Status is >= 200 and < 300,
                $"Verwacht succesvolle boeking (2xx), kreeg {response.Status}.\nBackend response: {response.Body}");

            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsOfPatientAsync(Piet));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountReferralsOfPatientAsync(Piet));
        }

        // =========================================================
        // AC-AFS-03_3 – Handmatig hetzelfde tijdstip kiezen
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-03_3_1")]
        public async Task TC_AFS_03_3_1_TweeMedewerkers_KiezenHetzelfdeTijdstip_TweedeBoekingWordtGeweigerd()
        {
            using var driverB = ExtraBrowser.Start();

            var planA =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            var planB =
                await OpenPlanningAsync(driverB, "devries@test.nl");

            planA.FillForm(Jan, FirstSlot);
            planB.FillForm(Piet, FirstSlot);

            // Medewerker B bevestigt als eerste.
            planB.Submit();
            planB.WaitForMessage();

            Assert.IsTrue(planB.HasSuccessMessage, planB.Message);
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot));

            // Medewerker A kiest hetzelfde tijdstip.
            planA.Submit();
            planA.WaitForMessage();

            Assert.IsTrue(planA.HasErrorMessage, planA.Message);

            // A gaat terug naar de detailstap en ziet onder de starttijd waarom het niet lukte.
            Assert.AreEqual("details", planA.CurrentStepId);
            Assert.IsTrue(planA.HasFieldError("startTime"));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsOfPatientAsync(Piet));
            Assert.AreEqual(0, await AfsAppointmentsQueries.CountAppointmentsOfPatientAsync(Jan));
        }

        [TestMethod, TestCategory("TC-AFS-03_3_2")]
        public async Task TC_AFS_03_3_2_Medewerker_BevestigtOpnieuwNaMislukteBoeking_WanneerTijdstipVrijIs()
        {
            await AfsAppointmentsQueries.BlockSpecialistExternalAsync(
                DeVries,
                FirstSlot,
                FirstSlot.AddHours(1));

            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            // Eerste poging: het gekozen tijdstip is geblokkeerd. Dat blijkt al op de detailstap.
            plan.FillUntilDetails(Jan, FirstSlot)
                .NextStepExpectingError("startTime");

            Assert.AreEqual("details", plan.CurrentStepId);
            StringAssert.Contains(plan.FieldError("startTime"), "niet beschikbaar");

            // De externe blokkade wordt verwijderd.
            await AfsAppointmentsQueries.ResetExternalEventsAsync();

            await AfsAppointmentsQueries.MakeOnlyAvailableAsync(
                DeVries, Specialism.KNO, WindowStart, WindowEnd);

            // Tweede poging: hetzelfde tijdstip is nu vrij.
            plan.NextStep("review");
            plan.Submit();
            plan.WaitForSuccessMessage();

            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsOfPatientAsync(Jan));
        }

        [TestMethod, TestCategory("TC-AFS-03_1_3")]
        public async Task TC_AFS_03_1_3_Medewerker_NaInplannen_KanNogEenAfspraakPlannen()
        {
            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Book(plan, Jan);

            Assert.IsTrue(plan.IsCreatedScreenShown);
            Assert.AreEqual(Jan, plan.CreatedPatient);

            plan.PlanAnother();

            Assert.IsFalse(plan.IsCreatedScreenShown);
            Assert.AreEqual("patient", plan.CurrentStepId);
            Assert.IsFalse(plan.HasMessage);
        }

        [TestMethod, TestCategory("TC-AFS-03_1_4")]
        public async Task TC_AFS_03_1_4_Medewerker_NaInplannen_GaatNaarAfspraken()
        {
            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Book(plan, Jan);
            plan.GoToAppointments();

            new WebDriverWait(Driver, TimeSpan.FromSeconds(10))
                .Until(d => new Uri(d.Url).AbsolutePath.TrimEnd('/') == "/afspraken");
        }

                // =========================================================
        // AC-AFS-03_4 – Het handmatige afsprakenformulier
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-03_4_1")]
        public async Task TC_AFS_03_4_1_Afsprakenpagina_ToontAlleBenodigdeFormuliervelden()
        {
            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Assert.AreEqual("patient", plan.CurrentStepId);
            Assert.IsTrue(plan.HasField("patient-id"));

            plan.FillPatientStep(Jan).NextStep("care");

            Assert.IsTrue(plan.HasField("treatment-code"));

            plan.FillCareStep().NextStep("details");

            Assert.IsTrue(plan.HasField("start-time"));
            Assert.IsTrue(plan.HasField("reason"));
            Assert.IsTrue(plan.HasField("questionnaire"));
            Assert.IsTrue(plan.HasField("urgency"));

            plan.FillDetailsStep(FirstSlot).NextStep("review");

            Assert.IsTrue(plan.HasField("submit"));
        }

        [TestMethod, TestCategory("TC-AFS-03_4_2")]
        public async Task TC_AFS_03_4_2_Medewerker_GaatVerderZonderPatientUitLijst_ZietFoutBijPatient()
        {
            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            plan.NextStepExpectingError("patientId");

            Assert.AreEqual("patient", plan.CurrentStepId);
            Assert.AreEqual("Kies voor wie de afspraak is.", plan.FieldError("patientId"));

            plan.TypePatient("Onbekende Patiënt")
                .NextStepExpectingError("patientId");

            Assert.AreEqual("patient", plan.CurrentStepId);
            StringAssert.Contains(plan.FieldError("patientId"), "staat niet in de lijst");

            // Met een patiënt uit de lijst mag de gebruiker wel verder.
            plan.FillPatientStep(Jan).NextStep("care");
        }

        // =========================================================
        // AC-AFS-03_6 – Specialist heeft al een afspraak
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-03_6_1")]
        public async Task TC_AFS_03_6_1_Medewerker_KiestTijdstipTerwijlEersteTijdstipBezetIs_VrijeTijdWordtOpgeslagen()
        {
            await AfsAppointmentsQueries.CreateAppointmentAsync(
                Jan, DeVries, FirstSlot);

            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Book(plan, Piet, FirstSlot.AddHours(1));

            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot.AddHours(1)));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsOfPatientAsync(Piet));
        }

        [TestMethod, TestCategory("TC-AFS-03_6_2")]
        public async Task TC_AFS_03_6_2_Medewerker_KiestTijdstipTussenTweeBestaandeAfspraken()
        {
            var middleSlot = FirstSlot.AddHours(1);
            var afterSlot = FirstSlot.AddHours(2);

            await AfsAppointmentsQueries.CreateAppointmentAsync(
                Jan, DeVries, FirstSlot);

            await AfsAppointmentsQueries.CreateAppointmentAsync(
                Piet, DeVries, afterSlot);

            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Book(plan, Anna, middleSlot);

            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, middleSlot));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, afterSlot));
        }

        // =========================================================
        // AC-AFS-03_7 – Twee medewerkers boeken tegelijk
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-03_7_1")]
        public async Task TC_AFS_03_7_1_TweeMedewerkers_BoekenParalleel_GeenDubbeleBoekingOpZelfdeTijdstip()
        {
            var patientJan =
                await AfsAppointmentsQueries.PatientIdAsync(Jan);

            var patientPiet =
                await AfsAppointmentsQueries.PatientIdAsync(Piet);

            using var driverB = ExtraBrowser.Start();

            // Both browsers must be on the client page, so their /api calls go through the Vite proxy.
            Driver.Navigate().GoToUrl(TestSettings.ClientUrl);
            driverB.Navigate().GoToUrl(TestSettings.ClientUrl);

            // Beide browsers gebruiken dezelfde specialist.
            LoginAs(Driver, "devries@test.nl");
            LoginAs(driverB, "devries@test.nl");

            var tokenA = BrowserApi.GetStoredToken(Driver);
            var tokenB = BrowserApi.GetStoredToken(driverB);

            Assert.IsFalse(string.IsNullOrWhiteSpace(tokenA), "Browser A heeft geen JWT-token.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(tokenB), "Browser B heeft geen JWT-token.");

            for (var run = 1; run <= 10; run++)
            {
                await AfsAppointmentsQueries.ResetAppointmentsAsync();

                var referralsBefore =
                    await AfsAppointmentsQueries.CountReferralsAsync();

                var taskA = Task.Run(() =>
                    BrowserApi.PostWithResponse(
                        Driver,
                        "/api/appointments/manual",
                        new
                        {
                            patientId = patientJan,
                            startTime = FirstSlot,
                            reason = "Testafspraak",
                            questionnaire = "",
                            urgency = (int)ReferralUrgency.Regulier,
                            treatmentCode = "KNO002"
                        }));

                var taskB = Task.Run(() =>
                    BrowserApi.PostWithResponse(
                        driverB,
                        "/api/appointments/manual",
                        new
                        {
                            patientId = patientPiet,
                            startTime = FirstSlot,
                            reason = "Testafspraak",
                            questionnaire = "",
                            urgency = (int)ReferralUrgency.Regulier,
                            treatmentCode = "KNO002"
                        }));

                var responses = await Task.WhenAll(taskA, taskB);

                var succeededCount =
                    responses.Count(r => r.Status is >= 200 and < 300);

                var conflictCount =
                    responses.Count(r => r.Status is 400 or 409 or 422);

                Assert.AreEqual(
                    2,
                    succeededCount + conflictCount,
                    $"Run {run}: A={responses[0].Status}, B={responses[1].Status}");

                Assert.IsTrue(
                    await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot) <= 1,
                    $"Run {run}: geen dubbele boeking op exact hetzelfde tijdstip.");

                Assert.AreEqual(
                    succeededCount,
                    await AfsAppointmentsQueries.CountTotalAppointmentsOfSpecialistAsync(DeVries));

                Assert.AreEqual(
                    referralsBefore + succeededCount,
                    await AfsAppointmentsQueries.CountReferralsAsync());
            }
        }

        // =========================================================
        // AC-AFS-03_8 – Afspraak buiten beschikbaarheid (persoonlijke iCal-agenda)
        // =========================================================

        [TestMethod, TestCategory("TC-AFS-03_8_1")]
        public async Task TC_AFS_03_8_1_Medewerker_PlantOpGeblokkeerdTijdstip_WordtGeweigerd()
        {
            await AfsAppointmentsQueries.BlockSpecialistExternalAsync(
                DeVries,
                FirstSlot,
                FirstSlot.AddHours(1));

            var referralsBefore =
                await AfsAppointmentsQueries.CountReferralsAsync();

            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            plan.FillUntilDetails(Jan, FirstSlot)
                .NextStepExpectingError("startTime");

            Assert.AreEqual("details", plan.CurrentStepId);
            StringAssert.Contains(plan.FieldError("startTime"), "niet beschikbaar");
            Assert.AreEqual(0, await AfsAppointmentsQueries.CountTotalAppointmentsOfSpecialistAsync(DeVries));
            Assert.AreEqual(referralsBefore, await AfsAppointmentsQueries.CountReferralsAsync());
        }

        [TestMethod, TestCategory("TC-AFS-03_8_2")]
        public async Task TC_AFS_03_8_2_Medewerker_KiestVrijTijdstipNaGeblokkeerdTijdstip()
        {
            await AfsAppointmentsQueries.BlockSpecialistExternalAsync(
                DeVries,
                FirstSlot,
                FirstSlot.AddHours(1));

            var expectedSlot = NextWorkdaySlot(FirstSlot);

            var plan =
                await OpenPlanningAsync(Driver, "devries@test.nl");

            Book(plan, Jan, expectedSlot);

            Assert.IsTrue(plan.HasSuccessMessage, plan.Message);
            Assert.AreEqual(0, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, FirstSlot));
            Assert.AreEqual(1, await AfsAppointmentsQueries.CountAppointmentsAsync(DeVries, expectedSlot));
        }

        [TestMethod, TestCategory("TC-AFS-03_8_3")]
        public async Task TC_AFS_03_8_3_Backend_WeigertAfspraakWanneerGekozenTijdstipInPersoonlijkeAgendaGeblokkeerdIs()
        {
            await AfsAppointmentsQueries.BlockSpecialistExternalAsync(
                DeVries,
                FirstSlot,
                FirstSlot.AddHours(1));

            var referralsBefore =
                await AfsAppointmentsQueries.CountReferralsAsync();

            Driver.Navigate().GoToUrl(TestSettings.ClientUrl);
            LoginAs(Driver, "devries@test.nl");

            var response = await PostAsync(Driver, Jan, FirstSlot);

            Assert.IsTrue(
                response.Status is 400 or 409 or 422,
                $"Verwacht weigering, kreeg {response.Status}.\nBackend response: {response.Body}");

            Assert.AreEqual(
                0,
                await AfsAppointmentsQueries.CountTotalAppointmentsOfSpecialistAsync(DeVries));

            Assert.AreEqual(
                referralsBefore,
                await AfsAppointmentsQueries.CountReferralsAsync());
        }
    }
}
