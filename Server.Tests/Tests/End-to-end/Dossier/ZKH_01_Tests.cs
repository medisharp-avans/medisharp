using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using Server.Tests.TestDb.DataInitializers.SpecialistPortal;

namespace Server.Tests.Tests.EndToEnd.Dossier;

[TestClass]
public class ZKH_01_Tests : EndToEndTestBase
{
    private const string Specialist1Email = Zkh01TestDataInitializer.Specialist1Email;
    private const string Specialist2Email = Zkh01TestDataInitializer.Specialist2Email;

    protected override Func<DbContext, Task>? GetTestDataInitializer() =>
        new Zkh01TestDataInitializer().SeedAsync;

    private static void LoginAs(IWebDriver driver, string email) =>
        new LoginPage(driver).LoginAs(email);

    // =========================================================
    // AC-ZKH-01_1 & AC-ZKH-01_2 – Recording a note & measurement
    // =========================================================

    [TestMethod, TestCategory("TC-ZKH-01_1_1")]
    public async Task TC_ZKH_01_1_1_Flow_FromStartPageCreateNoteAsConcept()
    {
        // Arrange
        var noteType = "Consultnotitie flow";
        var noteText = "Alleen vrije tekst opgeslagen als concept.";
        LoginAs(Driver, Specialist1Email);
        var form = new ResearchResultStartPage(Driver).Open().OpenNewResearchResult();

        // Act
        form.ChoosePatient(Zkh01TestDataInitializer.Patient1Name);
        form.Wizard.Next("details");
        form.FillDetails("Concept", noteType, note: noteText);
        form.Wizard.Next("attachments");
        form.Wizard.Next("review");
        form.Submit();
        var createdId = await ZkhResearchResultQueries.FindResultIdByTypeAsync(noteType);

        // Assert
        Assert.IsNotNull(createdId);
        Assert.AreEqual("Concept", await ZkhResearchResultQueries.StatusByIdAsync(createdId.Value));
    }

    [TestMethod, TestCategory("TC-ZKH-01_2_1")]
    public async Task TC_ZKH_01_2_1_Flow_DirectCreateMeasurementWithoutAttachment()
    {
        // Arrange
        var measurementType = "Bloeddrukmeting flow";
        LoginAs(Driver, Specialist1Email);
        var form = new NewResearchResultsPage(Driver).Open();

        // Act
        form.ChoosePatient(Zkh01TestDataInitializer.Patient1Name);
        form.Wizard.Next("details");
        form.FillDetails("Definitief", measurementType, value: "124/78 mmHg", note: "Zonder bijlage");
        form.Wizard.Next("attachments");
        form.Wizard.Next("review");
        var overview = form.Submit().OpenSpecialistOverview();
        var createdId = await ZkhResearchResultQueries.FindResultIdByTypeAsync(measurementType);

        // Assert
        Assert.IsNotNull(createdId);
        Assert.IsTrue(overview.HasResult(createdId.Value));
        Assert.IsFalse(overview.CanEdit(createdId.Value));
        Assert.IsFalse(overview.CanDelete(createdId.Value));
    }

    // =========================================================
    // AC-ZKH-01_3 & AC-ZKH-01_4 – Editing & attachment flow
    // =========================================================

    [TestMethod, TestCategory("TC-ZKH-01_3_1")]
    public async Task TC_ZKH_01_3_1_Flow_DirectEditAddAttachmentToMeasurement()
    {
        // Arrange
        var draftId = await ZkhResearchResultQueries.FindResultIdByTypeAsync(Zkh01TestDataInitializer.DraftTypeForEdit);
        Assert.IsNotNull(draftId);
        var beforeCount = await ZkhResearchResultQueries.AttachmentCountByResultIdAsync(draftId.Value);
        var tempFile = Path.Combine(Path.GetTempPath(), $"zkh01-ecg-{Guid.NewGuid()}.pdf");
        File.WriteAllBytes(tempFile, "%PDF-1.4\n%%EOF"u8.ToArray());

        try
        {
            LoginAs(Driver, Specialist1Email);
            var editPage = new EditResearchResultsPage(Driver).Open(draftId.Value);

            // Act
            editPage.AddFiles(tempFile);
            editPage.Save();
            var afterCount = await ZkhResearchResultQueries.AttachmentCountByResultIdAsync(draftId.Value);

            // Assert
            Assert.AreEqual(beforeCount + 1, afterCount);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod, TestCategory("TC-ZKH-01_4_1")]
    public async Task TC_ZKH_01_4_1_Flow_StartToOverviewClickEditAndUpdateDraft()
    {
        // Arrange
        var draftId = await ZkhResearchResultQueries.FindResultIdByTypeAsync(Zkh01TestDataInitializer.DraftTypeForEdit);
        Assert.IsNotNull(draftId);
        LoginAs(Driver, Specialist1Email);
        var overview = new ResearchResultStartPage(Driver).Open().OpenSpecialistOverview();

        // Act
        var editPage = overview.ClickEdit(draftId.Value);
        editPage.EditFields(type: "Bloedonderzoek aangepast", value: "Hb: 9.0 mmol/L");
        var updatedOverview = editPage.Save().OpenSpecialistOverview();

        // Assert
        Assert.AreEqual("Bloedonderzoek aangepast", updatedOverview.TypeOf(draftId.Value));
        Assert.IsTrue(updatedOverview.ValueTextOf(draftId.Value).Contains("9.0 mmol/L"));
    }

    // =========================================================
    // AC-ZKH-01_5 – Separation, deleting & authorization
    // =========================================================

    [TestMethod, TestCategory("TC-ZKH-01_5_1")]
    public async Task TC_ZKH_01_5_1_Flow_DirectOverviewChecksItemIsolation()
    {
        // Arrange
        var draftId = await ZkhResearchResultQueries.FindResultIdByTypeAsync(Zkh01TestDataInitializer.DraftTypeForEdit);
        var patient2Id = await ZkhResearchResultQueries.FindResultIdByTypeAsync(Zkh01TestDataInitializer.Patient2Type);
        Assert.IsNotNull(draftId);
        Assert.IsNotNull(patient2Id);
        LoginAs(Driver, Specialist1Email);
        var overview = new MedicalResultsPage(Driver).OpenSpecialist();

        // Act
        overview.ToggleCard(draftId.Value);
        var draftNote = overview.NoteOf(draftId.Value);
        var isPatient2DetailsShown = overview.IsDetailsShown(patient2Id.Value);

        // Assert
        Assert.IsTrue(overview.IsDetailsShown(draftId.Value));
        Assert.IsTrue(draftNote.Contains("patiënt 1", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(draftNote.Contains("Alleen bij patiënt 2 zichtbaar", StringComparison.Ordinal));
        Assert.IsFalse(isPatient2DetailsShown, "Details van het item van patiënt 2 mogen niet geopend zijn.");
    }

    [TestMethod, TestCategory("TC-ZKH-01_5_2")]
    public async Task TC_ZKH_01_5_2_Flow_OtherSpecialistCannotSeeDraft()
    {
        // Arrange
        var draftId = await ZkhResearchResultQueries.FindResultIdByTypeAsync(Zkh01TestDataInitializer.DraftTypeForEdit);
        Assert.IsNotNull(draftId);
        LoginAs(Driver, Specialist2Email);

        // Act
        var (statusCode, _) = BrowserApi.GetWithResponse(Driver, $"api/dossier/researchresults/{draftId.Value}");

        // Assert
        // Another specialist's result is reported as not found, so its existence is not revealed.
        Assert.AreEqual(404, statusCode);
    }
}