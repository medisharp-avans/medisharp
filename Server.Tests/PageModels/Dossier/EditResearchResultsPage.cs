using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Dossier
{
    /// <summary>Formulier voor het bewerken van een bestaand concept (/onderzoeksresultaten/specialist/bewerken/:id).</summary>
    public class EditResearchResultsPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By StatusSelect = TestId("edit-research-result-status");
        private static readonly By TypeInput = TestId("edit-research-result-type");
        private static readonly By ValueInput = TestId("edit-research-result-value");
        private static readonly By NoteInput = TestId("edit-research-result-note");
        private static readonly By SaveButton = TestId("save-research-result-button");
        private static readonly By AttachmentError = TestId("edit-research-result-attachments-error");

        private static By ToggleRemoveAttachment(string attachmentId) =>
            TestId($"toggle-remove-attachment-{attachmentId}");

        public EditResearchResultsPage Open(int id)
        {
            Navigate($"onderzoeksresultaten/specialist/bewerken/{id}");
            return WaitForLoaded();
        }

        public EditResearchResultsPage WaitForLoaded()
        {
            Driver.WaitForElement(SaveButton);
            return this;
        }

        public EditResearchResultsPage EditFields(
            string? status = null,
            string? type = null,
            string? value = null,
            string? note = null)
        {
            if (status is not null) Select(StatusSelect, status, "Status");
            if (type is not null) Type(TypeInput, type, "Onderzoekstype");
            if (value is not null) Type(ValueInput, value, "Waarde / uitkomst");
            if (note is not null) Type(NoteInput, note, "Toelichting");
            return this;
        }

        public EditResearchResultsPage ToggleRemoveAttachmentById(string attachmentId)
        {
            Click(ToggleRemoveAttachment(attachmentId), $"Verwijder/zet terug bijlage {attachmentId}");
            return this;
        }

        public EditResearchResultsPage AddFiles(params string[] paths)
        {
            var fileInput = Driver.WaitForElement(By.CssSelector("input[type='file']"));
            foreach (var path in paths)
            {
                fileInput.SendKeys(Path.GetFullPath(path));
            }
            return this;
        }

        public string AttachmentErrorText => Driver.WaitForElement(AttachmentError).Text.Trim();

        public ResearchResultStartPage Save()
        {
            Click(SaveButton, "Wijzigingen opslaan");
            Driver.WaitForElement(By.CssSelector("a[href*='/onderzoeksresultaten/specialist']"));
            return new ResearchResultStartPage(Driver);
        }
    }
}