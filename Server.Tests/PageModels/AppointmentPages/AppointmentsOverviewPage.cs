using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.AppointmentPages
{
    /// <summary>
    /// The appointments overview (/afspraken) with the cancel dialog (AFS-04a) and the reschedule dialog (AFS-04b).
    /// Rows, statuses and buttons are found by the id of the appointment.
    /// </summary>
    public class AppointmentsOverviewPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By Table = TestId("appointments-table");
        private static readonly By Empty = TestId("appointments-empty");
        private static readonly By Message = TestId("appointments-message");
        private static readonly By CancelDialog = TestId("cancel-dialog");
        private static readonly By CancelConfirm = TestId("cancel-dialog-confirm");
        private static readonly By CancelBack = TestId("cancel-dialog-cancel");
        private static readonly By LateWarning = TestId("cancel-dialog-late-warning");
        private static readonly By CancelError = TestId("cancel-dialog-error");

        private static By Row(int id) => TestId($"appointment-row-{id}");
        private static By Status(int id) => TestId($"appointment-status-{id}");
        private static By CancelButton(int id) => TestId($"appointment-cancel-{id}");

        /// <summary>Opens /afspraken and waits until the list (or the empty message) is shown.</summary>
        public AppointmentsOverviewPage Open()
        {
            Navigate("afspraken");
            Wait("Het afsprakenoverzicht werd niet geladen.")
                .Until(d => d.FindElements(Table).Count > 0 || d.FindElements(Empty).Count > 0);
            return this;
        }

        /// <summary>True when the appointment is in the list.</summary>
        public bool HasRow(int id) => Exists(Row(id));

        /// <summary>The status label of the appointment, for example "Gepland" or "Te laat geannuleerd".</summary>
        public string StatusOf(int id) => Driver.WaitForElement(Status(id)).Text.Trim();

        /// <summary>True when the appointment has an "Annuleren" button.</summary>
        public bool HasCancelButton(int id) => Exists(CancelButton(id));

        /// <summary>Clicks "Annuleren" in the row and waits for the dialog.</summary>
        public AppointmentsOverviewPage StartCancel(int id)
        {
            Click(CancelButton(id), $"Annuleren bij afspraak {id}");
            Driver.WaitForElement(CancelConfirm);
            return this;
        }

        /// <summary>True when the dialog warns that the costs are for the patient (AC-AFS-04a_5).</summary>
        public bool IsLateWarningShown => Exists(LateWarning) && Driver.FindElement(LateWarning).Displayed;

        /// <summary>Confirms the cancellation in the dialog and waits until the dialog is closed or shows an error.</summary>
        public AppointmentsOverviewPage ConfirmCancel()
        {
            Click(CancelConfirm, "Bevestigen in het annuleervenster");
            Wait("Het annuleervenster sloot niet en toonde geen fout.")
                .Until(d => !IsDialogOpen() || d.FindElements(CancelError).Count > 0);
            return this;
        }

        /// <summary>Closes the dialog with "Terug" without cancelling.</summary>
        public AppointmentsOverviewPage GoBack()
        {
            Click(CancelBack, "Terug in het annuleervenster");
            Wait("Het annuleervenster bleef open.").Until(_ => !IsDialogOpen());
            return this;
        }

        /// <summary>The success or error message above the list.</summary>
        public string WaitForMessage() => Driver.WaitForElement(Message).Text.Trim();

        /// <summary>Waits until the status label of the appointment has this text.</summary>
        public void WaitForStatus(int id, string expected) =>
            Wait($"Afspraak {id} kreeg niet de status '{expected}'.")
                .Until(_ => Exists(Status(id)) && Driver.FindElement(Status(id)).Text.Trim() == expected);

        private bool IsDialogOpen() =>
            ((IJavaScriptExecutor)Driver).ExecuteScript(
                "const d = document.querySelector(\"[data-testid='cancel-dialog']\"); return !!d && d.open;") is true;

        private WebDriverWait Wait(string message) => new(Driver, TestSettings.Timeout) { Message = message };
    }
}
