using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.DataInitializers.GeneralPractitionerPortal;

namespace Server.Tests.Tests.EndToEnd.GeneralPractitionerPortal;

[TestClass]
public class HUI_02_Tests : EndToEndTestBase
{
    private const string GeneralPractitionerAEmail = Hui02TestDataInitializer.GeneralPractitionerAEmail;
    private const string GeneralPractitionerBEmail = Hui02TestDataInitializer.GeneralPractitionerBEmail;

    private const string AssignedPatientEmail = PatTestDataInitializer.PatientAEmail;
    private const string OtherGpPatientEmail = PatTestDataInitializer.PatientBEmail;
    private const string AssignedPatientName = "Jan Jansen";
    private const string UniqueOtherGpPatientMarker = Hui02TestDataInitializer.OtherGpPatientUniqueMarker;

    protected override Func<DbContext, Task>? GetTestDataInitializer() =>
        new Hui02TestDataInitializer().SeedAsync;

    private static void LoginAs(IWebDriver driver, string email) =>
        new LoginPage(driver).LoginAs(email);

    private static MedicalResultsPage OpenMedicalResultsAs(IWebDriver driver, string email)
    {
        LoginAs(driver, email);
        return new MedicalResultsPage(driver).Open();
    }

    // =========================================================
    // AC-HUI-02_1 – Uitslag verschijnt na of voor vrijgave
    // =========================================================

    [TestMethod, TestCategory("TC-HUI-02_1_1")]
    public async Task TC_HUI_02_1_1_GeneralPractitioner_SeesDraftAndDefinitiveResultsOfReferredPatient()
    {
        var resultId = await PatResearchResultQueries.FirstResearchResultIdByEmailAsync(AssignedPatientEmail);
        Assert.IsNotNull(resultId, "Verwacht ten minste één onderzoeksuitslag voor de verwezen patiënt.");

        var page = OpenMedicalResultsAs(Driver, GeneralPractitionerAEmail);

        Assert.IsFalse(page.IsEmptyShown, "Lijst met onderzoeksuitslagen mag niet leeg zijn voor de huisarts.");
        Assert.IsGreaterThan(0, page.VisibleResultCount, "Verwacht zichtbare uitslagen voor de huisarts.");
        Assert.IsTrue(page.HasResult(resultId.Value), $"Verwacht uitslag #{resultId.Value} in het overzicht van Huisarts A.");
        Assert.Contains("Conceptbloedonderzoek", Driver.PageSource, StringComparison.OrdinalIgnoreCase);

        page.ToggleCard(resultId.Value);

        Assert.IsTrue(page.IsDetailsShown(resultId.Value), "Details van de uitgeklapte uitslag moeten zichtbaar zijn.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(page.AuthorOf(resultId.Value)), "Verwacht naam van de specialist/invoerder in de details.");
        Assert.Contains(AssignedPatientName, Driver.PageSource, StringComparison.OrdinalIgnoreCase);
    }

    // =========================================================
    // AC-HUI-02_2 – Alleen uitslagen van eigen patiënten
    // =========================================================

    [TestMethod, TestCategory("TC-HUI-02_2_1")]
    public async Task TC_HUI_02_2_1_GeneralPractitionerA_OnlySeesOwnPatientsAndNotGpBPatients()
    {
        var otherGpResultId = await PatResearchResultQueries.FirstResearchResultIdByEmailAsync(OtherGpPatientEmail);
        Assert.IsNotNull(otherGpResultId, "Verwacht een onderzoeksuitslag van een patiënt van een andere huisarts.");

        var page = OpenMedicalResultsAs(Driver, GeneralPractitionerAEmail);

        Assert.IsFalse(
            page.HasResult(otherGpResultId.Value),
            $"Uitslag #{otherGpResultId.Value} van een patiënt van Huisarts B mag niet zichtbaar zijn voor Huisarts A.");
        Assert.DoesNotContain(UniqueOtherGpPatientMarker, Driver.PageSource);
    }

    [TestMethod, TestCategory("TC-HUI-02_2_2")]
    public async Task TC_HUI_02_2_2_DirectApiCallForOtherGpPatientResearchResultIsBlocked()
    {
        var otherGpResultId = await PatResearchResultQueries.FirstResearchResultIdByEmailAsync(OtherGpPatientEmail);
        Assert.IsNotNull(otherGpResultId, "Verwacht een onderzoeksuitslag van een patiënt van een andere huisarts.");

        LoginAs(Driver, GeneralPractitionerAEmail);

        var response = BrowserApi.GetWithResponse(
            Driver,
            $"/api/dossier/researchresults/{otherGpResultId.Value}");

        Assert.IsTrue(
            response.Status is 403 or 404,
            $"Verwacht 403 of 404 bij directe toegang tot uitslag van een niet-eigen patiënt, maar kreeg {response.Status}.\nBackend response: {response.Body}");

        Assert.DoesNotContain(UniqueOtherGpPatientMarker, response.Body);
    }

    // =========================================================
    // AC-HUI-02_3 – Huisarts hoeft niets door te sturen
    // =========================================================

    [TestMethod, TestCategory("TC-HUI-02_3_1")]
    public async Task TC_HUI_02_3_1_ReleasedResultIsDirectlyVisibleToPatientWithoutGpForwarding()
    {
        var resultId = await PatResearchResultQueries.FirstResearchResultIdByEmailAsync(AssignedPatientEmail);
        Assert.IsNotNull(resultId, "Verwacht een vrijgegeven uitslag voor de verwezen patiënt.");

        // Huisarts hoeft geen doorstuuractie uit te voeren om de uitslag bij de patiënt te krijgen
        var gpPage = OpenMedicalResultsAs(Driver, GeneralPractitionerAEmail);
        Assert.IsTrue(gpPage.HasResult(resultId.Value), $"Verwacht uitslag #{resultId.Value} bij Huisarts A.");

        var patientPage = OpenMedicalResultsAs(Driver, AssignedPatientEmail);
        Assert.IsTrue(
            patientPage.HasResult(resultId.Value),
            $"Verwacht dat de patiënt uitslag #{resultId.Value} direct ziet zonder tussenkomst van de huisarts.");
    }
}
