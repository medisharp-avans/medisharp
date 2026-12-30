using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Appointments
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
        private static readonly By OpenAppointments = By.LinkText("Open afspraken");
        private static readonly By StatusFilter = TestId("appointments-status-filter");
        private static readonly By CancelDialog = TestId("cancel-dialog");
        private static readonly By CancelConfirm = TestId("cancel-dialog-confirm");
        private static readonly By CancelBack = TestId("cancel-dialog-cancel");
        private static readonly By LateWarning = TestId("cancel-dialog-late-warning");
        private static readonly By CancelError = TestId("cancel-dialog-error");

        private static By Row(int id) => TestId($"appointment-row-{id}");
        private static By Status(int id) => TestId($"appointment-status-{id}");
        private static By CancelButton(int id) => TestId($"appointment-cancel-{id}");

        /// <summary>
        /// Opens /afspraken and shows all statuses (the page starts on "Gepland"), so cancelled
        /// appointments stay in the list.
        /// </summary>
        public AppointmentsOverviewPage Open()
        {
            Navigate("afspraken");
            Wait("Het afsprakenoverzicht werd niet geladen.")
                .Until(d => d.FindElements(StatusFilter).Count > 0 || d.FindElements(Empty).Count > 0
                            || d.FindElements(OpenAppointments).Count > 0);
            // A specialist first gets the two actions; the list is behind "Open afspraken".
            if (Exists(OpenAppointments))
            {
                Click(OpenAppointments, "Open afspraken");
                Wait("Het afsprakenoverzicht werd niet geladen.")
                    .Until(d => d.FindElements(StatusFilter).Count > 0 || d.FindElements(Empty).Count > 0);
            }
            if (Exists(StatusFilter))
                Select(StatusFilter, "", "Statusfilter");
            return this;
        }

        /// <summary>Opens /afspraken as a patient, without touching the filter: all statuses are shown (PAT-02b).</summary>
        public AppointmentsOverviewPage OpenAsPatient()
        {
            Navigate("afspraken");
            Driver.WaitForElement(Table);
            return this;
        }

        /// <summary>Chooses a status in the filter, for example "Voltooid".</summary>
        public AppointmentsOverviewPage FilterOn(string status)
        {
            Select(StatusFilter, status, "Statusfilter");
            return this;
        }

        /// <summary>The ids of the appointments, in the order of the list.</summary>
        public List<int> RowIds =>
            Driver.FindElements(By.CssSelector("[data-testid^='appointment-row-']"))
                .Select(row => int.Parse(row.GetDomAttribute("data-testid")!["appointment-row-".Length..]))
                .ToList();

        /// <summary>The text of the whole row.</summary>
        public string RowText(int id) => Driver.WaitForElement(Row(id)).Text;

        /// <summary>True when the row says "Komt nog".</summary>
        public bool IsUpcoming(int id) => Exists(TestId($"appointment-upcoming-{id}"));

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

        // =========================================================
        // Verzetten (AFS-04b)
        // =========================================================

        private static readonly By RescheduleConfirm = TestId("reschedule-dialog-confirm");
        private static readonly By RescheduleError = TestId("reschedule-dialog-error");
        private static readonly By SlotSelect = By.Id("reschedule-slot");
        private static By RescheduleButton(int id) => TestId($"appointment-reschedule-{id}");

        /// <summary>True when the appointment has a "Verzetten" button.</summary>
        public bool HasRescheduleButton(int id) => Exists(RescheduleButton(id));

        /// <summary>Clicks "Verzetten" in the row and waits until the free slots are loaded.</summary>
        public AppointmentsOverviewPage StartReschedule(int id)
        {
            Click(RescheduleButton(id), $"Verzetten bij afspraak {id}");
            Wait("De vrije tijdsloten werden niet geladen.")
                .Until(d => d.FindElements(SlotSelect).Count > 0
                            || d.FindElements(TestId("reschedule-dialog-no-slots")).Count > 0
                            || d.FindElements(RescheduleError).Count > 0);
            return this;
        }

        /// <summary>The start times (ISO, Dutch time) of the free slots in the list.</summary>
        public List<DateTime> OfferedSlotStarts() =>
            Driver.FindElements(By.CssSelector("#reschedule-slot-listbox [role='option']"))
                .Select(o => o.GetDomAttribute("data-value"))
                .Where(v => !string.IsNullOrEmpty(v))
                .Select(v => DateTime.Parse(v!))
                .ToList();

        /// <summary>Chooses the slot that starts at this time.</summary>
        public AppointmentsOverviewPage ChooseSlot(DateTime start)
        {
            Select(SlotSelect, start.ToString("yyyy-MM-ddTHH:mm:ss"), "Nieuw tijdslot");
            return this;
        }

        /// <summary>Confirms the reschedule and waits until the dialog is closed or shows an error.</summary>
        public AppointmentsOverviewPage ConfirmReschedule()
        {
            Click(RescheduleConfirm, "Bevestigen in het verzetvenster");
            Wait("Het verzetvenster sloot niet en toonde geen fout.")
                .Until(d => !IsDialogOpen("reschedule-dialog") || d.FindElements(RescheduleError).Count > 0);
            return this;
        }

        /// <summary>The error in the reschedule dialog.</summary>
        public string RescheduleErrorText => Driver.WaitForElement(RescheduleError).Text.Trim();

        private bool IsDialogOpen(string testId = "cancel-dialog") =>
            ((IJavaScriptExecutor)Driver).ExecuteScript(
                $"const d = document.querySelector(\"[data-testid='{testId}']\"); return !!d && d.open;") is true;

        private QuickWait Wait(string message) => new(Driver, TestSettings.Timeout) { Message = message };
    }
}
