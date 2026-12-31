using OpenQA.Selenium;
using Server.Tests.PageModels.Components;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Dossier
{
    /// <summary>Wizard voor het aanmaken van een nieuw onderzoeksresultaat (/onderzoeksresultaten/nieuw).</summary>
    public class NewResearchResultsPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By PatientSelect = TestId("patient-id");
        private static readonly By StatusSelect = TestId("research-result-status-select");
        private static readonly By TypeInput = TestId("research-result-type");
        private static readonly By ValueInput = TestId("research-result-value");
        private static readonly By NoteInput = TestId("research-result-note");
        private static readonly By AttachmentInput = TestId("edit-research-result-attachments-input, [data-testid$='-input'][type='file']");
        private static readonly By AttachmentError = By.CssSelector("[data-testid$='-error'][role='status']");
        private static readonly By SubmitButton = TestId("submit");

        public StepFormComponent Wizard => new(Driver);

        public NewResearchResultsPage Open()
        {
            Navigate("onderzoeksresultaten/nieuw");
            return WaitForLoaded();
        }

        public NewResearchResultsPage WaitForLoaded()
        {
            Wizard.WaitForStep("patient");
            return this;
        }

        public NewResearchResultsPage ChoosePatient(string patientOptionValue)
        {
            SelectFromSearch(PatientSelect, patientOptionValue, "Patiënt");
            return this;
        }

        public NewResearchResultsPage FillDetails(
            string status,
            string type,
            string? value = null,
            string? note = null)
        {
            Select(StatusSelect, status, "Status");
            Type(TypeInput, type, "Onderzoekstype");
            if (value is not null) Type(ValueInput, value, "Waarde / uitkomst");
            if (note is not null) Type(NoteInput, note, "Toelichting");
            return this;
        }

        public NewResearchResultsPage AddFiles(params string[] paths)
        {
            var fileInput = Driver.WaitForElement(By.CssSelector("input[type='file']"));
            foreach (var path in paths)
            {
                fileInput.SendKeys(Path.GetFullPath(path));
            }
            return this;
        }

        public string AttachmentErrorText => Driver.WaitForElement(AttachmentError).Text.Trim();

        public ResearchResultStartPage Submit()
        {
            Click(SubmitButton, "Onderzoeksresultaat opslaan");
            Driver.WaitForElement(TestId("message"));
            return new ResearchResultStartPage(Driver);
        }
    }
}