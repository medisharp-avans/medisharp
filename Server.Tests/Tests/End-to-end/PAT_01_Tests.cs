using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using Server.Tests.PageModels.AuthPages;
using Server.Tests.PageModels.DossierPages;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Tests.Utils;
using System.Net;
using System.Net.Http.Headers;

namespace Server.Tests.Tests.EndToEnd
{
    [TestClass]
    public class PAT_01_Tests : EndToEndTestBase
    {
        private const string PatientAEmail = "jan.jansen@test.nl";
        private const string PatientBEmail = "piet.pietersen@test.nl";
        private const string PatientCEmail = "anna.deboer@test.nl";
        private const string PatientAName = "Jan Jansen";
        private const string PatientCName = "Anna de Boer";
        private const string UniquePatientBMarker = "UNIEK-PAT-B-998877";

        protected override Func<DbContext, Task>? GetTestDataInitializer() =>
            new PatTestDataInitializer().SeedAsync;

        private static void LoginAs(IWebDriver driver, string email) =>
            new LoginPage(driver).LoginAs(email);

        private static MedicalResultsPage OpenMedicalResultsAs(IWebDriver driver, string email)
        {
            LoginAs(driver, email);
            return new MedicalResultsPage(driver).Open();
        }

        // =========================================================
        // AC-PAT-01_1 – Notities en uitslagen inzien
        // =========================================================

        [TestMethod, TestCategory("TC-PAT-01_1_1")]
        public async Task TC_PAT_01_1_1_PatientA_SeesOwnResearchResultsWithDateAndSpecialist()
        {
            var firstResultId = await PatResearchResultQueries.FirstResearchResultIdByEmailAsync(PatientAEmail);
            Assert.IsNotNull(firstResultId, "Verwacht ten minste één onderzoeksuitslag voor Patiënt A.");

            var page = OpenMedicalResultsAs(Driver, PatientAEmail);

            Assert.IsFalse(page.IsEmptyShown, "Lijst met onderzoeksuitslagen mag niet leeg zijn voor Patiënt A.");
            Assert.IsGreaterThan(0, page.VisibleResultCount, "Verwacht zichtbare uitslagen voor Patiënt A.");
            Assert.IsTrue(page.HasResult(firstResultId.Value), $"Verwacht uitslag #{firstResultId.Value} in het overzicht van Patiënt A.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(page.ReleasedAtTextOf(firstResultId.Value)), "Verwacht een datum bij de uitslag.");

            page.ToggleCard(firstResultId.Value);

            Assert.IsTrue(page.IsDetailsShown(firstResultId.Value), "Details van de uitgeklapte uitslag moeten zichtbaar zijn.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(page.AuthorOf(firstResultId.Value)), "Verwacht naam van de specialist in de details.");
        }

        [TestMethod, TestCategory("TC-PAT-01_1_2")]
        public async Task TC_PAT_01_1_2_PatientA_SeesDossierWithoutRawMachineData()
        {
            var patientACount = await PatResearchResultQueries.CountResearchResultsOfPatientAsync(PatientAName);
            Assert.IsGreaterThan(0, patientACount, "Dossier van Patiënt A moet uitslagen bevatten.");

            var page = OpenMedicalResultsAs(Driver, PatientAEmail);

            Assert.IsFalse(page.IsEmptyShown, "Dossier van Patiënt A moet uitslagen bevatten.");
            Assert.IsGreaterThan(0, page.VisibleResultCount);

            var pageSource = Driver.PageSource;
            Assert.DoesNotContain("Ruwe machinedata", pageSource, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("RawMachineData", pageSource, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("MachineData", pageSource, StringComparison.OrdinalIgnoreCase);
        }

        // =========================================================
        // AC-PAT-01_2 – Nooit het dossier van een ander
        // =========================================================

        [TestMethod, TestCategory("TC-PAT-01_2_1")]
        public async Task TC_PAT_01_2_1_PatientA_OnlySeesOwnResearchResultsAndNotPatientB()
        {
            var patientBResultId = await PatResearchResultQueries.FirstResearchResultIdByEmailAsync(PatientBEmail);
            Assert.IsNotNull(patientBResultId, "Verwacht een onderzoeksuitslag voor Patiënt B om isolatie te toetsen.");

            var page = OpenMedicalResultsAs(Driver, PatientAEmail);

            Assert.IsFalse(page.HasResult(patientBResultId.Value), $"Uitslag #{patientBResultId.Value} van Patiënt B mag niet zichtbaar zijn voor Patiënt A.");
            Assert.DoesNotContain(UniquePatientBMarker, Driver.PageSource);
        }

        [TestMethod, TestCategory("TC-PAT-01_2_2")]
        public async Task TC_PAT_01_2_2_DirectApiCallForOtherPatientResearchResultIsBlocked()
        {
            var patientBResultId = await PatResearchResultQueries.FirstResearchResultIdByEmailAsync(PatientBEmail);
            Assert.IsNotNull(patientBResultId, "Verwacht een onderzoeksuitslag van Patiënt B.");

            LoginAs(Driver, PatientAEmail);

            var response = BrowserApi.GetWithResponse(
                Driver,
                $"/api/dossier/researchresults/{patientBResultId.Value}");

            Assert.IsTrue(
                response.Status is 403 or 404,
                $"Verwacht 403 of 404 bij directe toegang tot uitslag van een andere patiënt, maar kreeg {response.Status}.\nBackend response: {response.Body}");

            Assert.DoesNotContain(UniquePatientBMarker, response.Body);
        }

        // =========================================================
        // AC-PAT-01_3 – Leeg dossier
        // =========================================================

        [TestMethod, TestCategory("TC-PAT-01_3_1")]
        public async Task TC_PAT_01_3_1_PatientC_WithEmptyDossierSeesEmptyStateMessage()
        {
            var patientCCount = await PatResearchResultQueries.CountResearchResultsOfPatientAsync(PatientCName);
            Assert.AreEqual(0, patientCCount, "Patiënt C mag nog geen onderzoeksuitslagen hebben.");

            var page = OpenMedicalResultsAs(Driver, PatientCEmail);

            Assert.IsTrue(page.IsEmptyShown, "Verwacht een duidelijke lege melding voor Patiënt C zonder uitslagen.");
            Assert.AreEqual(0, page.VisibleResultCount);
            Assert.Contains("nog geen onderzoeksuitslagen", page.EmptyStateText, StringComparison.OrdinalIgnoreCase);
        }

        // =========================================================
        // Extra flow-checks
        // =========================================================

        [TestMethod]
        public async Task PatientA_CanExpandAndCollapseResearchResultCardWithDetailsAndAttachments()
        {
            var firstResultId = await PatResearchResultQueries.FirstResearchResultIdByEmailAsync(PatientAEmail);
            Assert.IsNotNull(firstResultId, "Verwacht ten minste één onderzoeksuitslag voor Patiënt A.");

            var page = OpenMedicalResultsAs(Driver, PatientAEmail);

            Assert.IsTrue(page.HasResult(firstResultId.Value), $"Verwacht uitslag #{firstResultId.Value} in het overzicht.");
            Assert.IsFalse(page.IsDetailsShown(firstResultId.Value), "Details moeten standaard ingeklapt zijn.");

            // Open de kaart en controleer details + bijlagensectie
            page.ToggleCard(firstResultId.Value);

            Assert.IsTrue(page.IsDetailsShown(firstResultId.Value), "Details moeten zichtbaar zijn na het openklappen.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(page.AuthorOf(firstResultId.Value)), "Verwacht een ingevulde behandelaar in de details.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(page.NoteOf(firstResultId.Value)), "Verwacht een toelichting in de details.");
            Assert.IsTrue(page.HasAttachmentsSection(firstResultId.Value), "Bijlagensectie moet zichtbaar zijn in de uitgeklapte kaart.");

            // Klap de kaart weer in en controleer dat de details verborgen zijn
            page.ToggleCard(firstResultId.Value);

            Assert.IsFalse(page.IsDetailsShown(firstResultId.Value), "Details moeten weer verborgen zijn na het inklappen.");
        }
    }
}