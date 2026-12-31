using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Dossier
{
    /// <summary>
    /// Page object for the research results overview (patient, general practitioner and specialist),
    /// including search, sorting, collapsible cards, editing, deleting and pagination.
    /// </summary>
    public class MedicalResultsPage(IWebDriver driver) : BasePage(driver)
    {
        // General & status
        private static readonly By BackToMedicalFileLink = TestId("back-to-medical-file-link");
        private static readonly By ResultsCount = TestId("results-count");
        private static readonly By Loading = TestId("research-results-loading");
        private static readonly By Error = TestId("research-results-error");
        private static readonly By EmptyState = TestId("empty-results-state");
        private static readonly By ResultsList = TestId("research-results-list");

        // Search, sort & reset
        private static readonly By SearchInput = TestId("research-results-search");
        private static readonly By SortSelect = TestId("research-results-sort");
        private static readonly By SortDirectionButton = TestId("research-results-sort-direction");
        private static readonly By ResetButton = TestId("research-results-reset");

        // Confirmation dialog for deleting a draft
        private static readonly By DeleteDialog = TestId("delete-research-result-dialog");
        private static readonly By ConfirmDeleteButton = By.CssSelector("[data-testid='delete-research-result-dialog'] button[data-testid='confirm-button'], [data-testid='delete-research-result-dialog'] [data-confirm]");

        // Pagination (PaginationControls)
        private static readonly By PaginationPrevious = TestId("pagination-previous");
        private static readonly By PaginationStatus = TestId("pagination-status");
        private static readonly By PaginationNext = TestId("pagination-next");

        // Dynamic locators per result, action and attachment
        private static By Item(int id) => TestId($"research-result-item-{id}");
        private static By Card(int id) => TestId($"research-result-card-{id}");
        private static By Type(int id) => TestId($"research-result-type-{id}");
        private static By ResultId(int id) => TestId($"research-result-id-{id}");
        private static By ReleasedAt(int id) => TestId($"research-result-released-at-{id}");
        private static By Value(int id) => TestId($"research-result-value-{id}");
        private static By Status(int id) => TestId($"research-result-status-{id}");
        private static By EditButton(int id) => TestId($"edit-research-result-{id}");
        private static By DeleteButton(int id) => TestId($"delete-research-result-{id}");
        private static By Details(int id) => TestId($"research-result-details-{id}");
        private static By Author(int id) => TestId($"research-result-author-{id}");
        private static By Note(int id) => TestId($"research-result-note-{id}");
        private static By AttachmentsSection(int id) => TestId($"research-result-attachments-{id}");
        private static By NoAttachments(int id) => TestId($"research-result-no-attachments-{id}");
        private static By AttachmentItem(string attachmentId) => TestId($"attachment-item-{attachmentId}");
        private static By DownloadAttachmentButton(string attachmentId) => TestId($"download-attachment-{attachmentId}");

        /// <summary>Opens the research results overview for patient/general practitioner.</summary>
        public MedicalResultsPage Open()
        {
            Navigate("medisch-dossier/onderzoeksresultaten");
            WaitForLoaded();
            return this;
        }

        /// <summary>Opens the specialist overview of created research results.</summary>
        public MedicalResultsPage OpenSpecialist()
        {
            Navigate("onderzoeksresultaten/specialist");
            WaitForLoaded();
            return this;
        }

        /// <summary>Waits until loading is done and the list, empty message or error is shown.</summary>
        public MedicalResultsPage WaitForLoaded()
        {
            Wait("De onderzoeksresultaten werden niet geladen.")
                .Until(d =>
                    d.FindElements(Loading).Count == 0 &&
                    (d.FindElements(ResultsList).Count > 0 ||
                     d.FindElements(EmptyState).Count > 0 ||
                     d.FindElements(Error).Count > 0));
            return this;
        }

        /// <summary>Clicks the back link at the top of the overview.</summary>
        public void GoBackToMedicalFile()
        {
            Click(BackToMedicalFileLink, "Teruglink");
        }

        public string ResultsCountText => Driver.WaitForElement(ResultsCount).Text.Trim();
        public bool IsEmptyShown => Exists(EmptyState) && Driver.FindElement(EmptyState).Displayed;
        public string EmptyStateText => Driver.WaitForElement(EmptyState).Text.Trim();
        public string ErrorText => Driver.WaitForElement(Error).Text.Trim();
        public int VisibleResultCount =>
            Driver.FindElements(By.CssSelector("[data-testid^='research-result-item-']")).Count;

        // =========================================================
        // Search, sort & clear
        // =========================================================

        public MedicalResultsPage Search(string term)
        {
            Type(SearchInput, term, "Zoekveld onderzoeksresultaten");
            return WaitForLoaded();
        }

        public MedicalResultsPage SortBy(string field)
        {
            Select(SortSelect, field, "Sorteren op");
            return WaitForLoaded();
        }

        public MedicalResultsPage ToggleSortDirection()
        {
            Click(SortDirectionButton, "Sorteervolgorde wisselen");
            return WaitForLoaded();
        }

        public MedicalResultsPage ResetFilters()
        {
            Click(ResetButton, "Zoek- en sorteerfilters wissen");
            return WaitForLoaded();
        }

        public bool HasResetButton => Exists(ResetButton) && Driver.FindElement(ResetButton).Displayed;

        // =========================================================
        // Specialist actions: edit & delete
        // =========================================================

        public bool CanEdit(int id) => Exists(EditButton(id));
        public bool CanDelete(int id) => Exists(DeleteButton(id));

        public EditResearchResultsPage ClickEdit(int id)
        {
            Click(EditButton(id), $"Bewerken onderzoeksresultaat #{id}");
            return new EditResearchResultsPage(Driver).WaitForLoaded();
        }

        public MedicalResultsPage DeleteDraftAndConfirm(int id)
        {
            Click(DeleteButton(id), $"Verwijderen concept #{id}");
            Driver.WaitForElement(DeleteDialog);
            Click(ConfirmDeleteButton, "Concept verwijderen bevestigen");
            return WaitForLoaded();
        }

        // =========================================================
        // Cards, details & attachments
        // =========================================================

        public bool HasResult(int id) => Exists(Item(id));
        public string TypeOf(int id) => Driver.WaitForElement(Type(id)).Text.Trim();
        public string ResultIdTextOf(int id) => Driver.WaitForElement(ResultId(id)).Text.Trim();
        public string ReleasedAtTextOf(int id) => Driver.WaitForElement(ReleasedAt(id)).Text.Trim();
        public string ValueTextOf(int id) => Driver.WaitForElement(Value(id)).Text.Trim();
        public string StatusOf(int id) => Driver.WaitForElement(Status(id)).Text.Trim();

        public MedicalResultsPage ToggleCard(int id)
        {
            var card = Driver.WaitForElement(Card(id));
            var toggleButton = card.FindElement(By.CssSelector("button[aria-expanded]"));
            toggleButton.Click();
            return this;
        }

        public bool IsDetailsShown(int id) =>
            Exists(Details(id)) && Driver.FindElement(Details(id)).Displayed;

        public string AuthorOf(int id) => Driver.WaitForElement(Author(id)).Text.Trim();
        public string NoteOf(int id) => Driver.WaitForElement(Note(id)).Text.Trim();
        public bool HasAttachmentsSection(int id) => Exists(AttachmentsSection(id));

        public bool HasNoAttachmentsMessage(int id) =>
            Exists(NoAttachments(id)) && Driver.FindElement(NoAttachments(id)).Displayed;

        public bool HasAttachment(string attachmentId) => Exists(AttachmentItem(attachmentId));

        public string AttachmentText(string attachmentId) =>
            Driver.WaitForElement(AttachmentItem(attachmentId)).Text.Trim();

        public MedicalResultsPage ClickDownloadAttachment(string attachmentId)
        {
            Click(DownloadAttachmentButton(attachmentId), $"Download bijlage {attachmentId}");
            return this;
        }

        // =========================================================
        // Pagination
        // =========================================================

        public bool IsPaginationVisible =>
            Exists(PaginationStatus) && Driver.FindElement(PaginationStatus).Displayed;

        public string PaginationStatusText => Driver.WaitForElement(PaginationStatus).Text.Trim();
        public bool CanGoPrevious => Exists(PaginationPrevious) && Driver.FindElement(PaginationPrevious).Enabled;
        public bool CanGoNext => Exists(PaginationNext) && Driver.FindElement(PaginationNext).Enabled;

        public MedicalResultsPage PreviousPage()
        {
            Click(PaginationPrevious, "Vorige pagina");
            return WaitForLoaded();
        }

        public MedicalResultsPage NextPage()
        {
            Click(PaginationNext, "Volgende pagina");
            return WaitForLoaded();
        }

        private WebDriverWait Wait(string message) => new(Driver, TestSettings.Timeout) { Message = message };
    }
}