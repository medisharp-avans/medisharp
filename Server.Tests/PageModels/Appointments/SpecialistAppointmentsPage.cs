using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Appointments
{
    /// <summary>One appointment in the day overview of the specialist.</summary>
    public record AppointmentRow(
        int Id, string Time, string Patient, string Status, bool CanComplete, int ActionCount);

    /// <summary>The day overview of the specialist (ZKH-03): date picker, list of appointments and the complete button.</summary>
    public class SpecialistAppointmentsPage(IWebDriver driver) : BasePage(driver)
    {
        private const string RowPrefix = "appointment-row-";

        // BaseInput puts the data-testid on its wrapper, so the input is found inside it
        private static readonly By DayViewButton = TestId("appointments-mode-day");
        private static readonly By DateField = By.CssSelector("[data-testid='appointments-date'] input");
        private static readonly By PreviousDayButton = TestId("appointments-previous-day");
        private static readonly By NextDayButton = TestId("appointments-next-day");
        private static readonly By SelectedDate = TestId("appointments-selected-date");
        private static readonly By EmptyMessage = TestId("appointments-empty");
        private static readonly By Rows = TestIdStartsWith(RowPrefix);

        /// <summary>Opens the overview and waits until the date picker is there.</summary>
        public SpecialistAppointmentsPage Open()
        {
            Navigate("afspraken/open");
            // A specialist lands on the start page at /afspraken; the overview itself is /afspraken/open. It opens on the 30/90 days overview (AFS-04); the day overview of ZKH-03 sits behind this button.
            Click(DayViewButton, "per dag");
            Driver.WaitForElement(DateField);
            return this;
        }

        /// <summary>Reloads the page, like the specialist pressing F5.</summary>
        public void Refresh()
        {
            TestLog.Step("Refresh the page");
            Driver.Navigate().Refresh();
            Click(DayViewButton, "per dag");
            Driver.WaitForElement(DateField);
        }

        public void GoToPreviousDay() => Click(PreviousDayButton, "vorige dag");

        public void GoToNextDay() => Click(NextDayButton, "volgende dag");

        public void SelectDate(DateTime day) => TypeDate(DateField, day, "datum");

        public void Complete(int appointmentId) =>
            Click(TestId($"appointment-complete-{appointmentId}"), $"voltooien van afspraak {appointmentId}");

        /// <summary>The text of the empty message, or null when it is not shown.</summary>
        public string? EmptyMessageText => Driver.FindElements(EmptyMessage).FirstOrDefault()?.Text;

        /// <summary>The rows as they are shown now (no waiting), in the order of the list.</summary>
        public IReadOnlyList<AppointmentRow> ReadRows() => [.. Driver.FindElements(Rows).Select(ToRow)];

        /// <summary>
        /// Waits until the overview shows this day with exactly these times, in this order (none: the empty message).
        /// Waiting on the times and not only on the date, because the list is loaded after the date has changed.
        /// </summary>
        public void WaitForDay(DateTime day, IReadOnlyList<string> expectedTimes)
        {
            var wait = new WebDriverWait(Driver, TestSettings.Timeout)
            {
                Message = $"The overview did not show {day:yyyy-MM-dd} with the times [{string.Join(", ", expectedTimes)}]."
            };

            wait.Until(_ =>
            {
                try
                {
                    return ShowsDay(day)
                        && ReadRows().Select(r => r.Time).SequenceEqual(expectedTimes)
                        && Exists(EmptyMessage) == (expectedTimes.Count == 0);
                }
                catch (WebDriverException e) when (e.IsElementGone())
                {
                    return false; // The list is being replaced; try again
                }
            });
        }

        /// <summary>Waits until this appointment shows this status.</summary>
        public void WaitForStatus(int appointmentId, string status)
        {
            var wait = new WebDriverWait(Driver, TestSettings.Timeout)
            {
                Message = $"Appointment {appointmentId} did not get the status '{status}'."
            };

            wait.Until(_ =>
            {
                try
                {
                    return ReadRows().Any(r => r.Id == appointmentId && r.Status == status);
                }
                catch (WebDriverException e) when (e.IsElementGone())
                {
                    return false;
                }
            });
        }

        private bool ShowsDay(DateTime day) =>
            Driver.FindElement(SelectedDate).GetDomAttribute("datetime") == day.ToString("yyyy-MM-dd");

        private static AppointmentRow ToRow(IWebElement row)
        {
            var id = int.Parse(row.GetDomAttribute("data-testid")![RowPrefix.Length..]);
            var completeButton = row.FindElement(TestId($"appointment-complete-{id}"));

            return new AppointmentRow(
                id,
                row.FindElement(TestId("appointment-time")).Text,
                row.FindElement(TestId("appointment-patient")).Text,
                row.FindElement(TestId("appointment-status")).Text,
                completeButton.Enabled,
                row.FindElements(By.TagName("button")).Count);
        }


    }
}