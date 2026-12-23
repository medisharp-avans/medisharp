using System.Globalization;
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Models.Enums;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.AppointmentPages
{
    public class SpecialistSchedulePage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By SpecialismSelect = By.Id("specialism");
        private static readonly By SpecialistSelect = By.Id("specialist");
        private static readonly By CalendarMonth = By.CssSelector("[data-testid='calendar-month']");
        private static readonly By PreviousMonth = By.CssSelector("[data-testid='previous-month']");
        private static readonly By NextMonth = By.CssSelector("[data-testid='next-month']");
        private static readonly By UnavailableIntervals =
            By.CssSelector("[data-testid='unavailable-interval']");

        public SpecialistSchedulePage Open()
        {
            Navigate("roosters");
            Driver.WaitForElement(SpecialismSelect);
            return this;
        }

        public SpecialistSchedulePage SelectSpecialist(int specialistId, DateTime date)
        {
            Select(SpecialismSelect, ((int)Specialism.KNO).ToString(), "specialisme KNO");

            var specialistValue = specialistId.ToString();
            new WebDriverWait(Driver, TestSettings.Timeout).Until(d =>
                d.FindElements(By.CssSelector("#specialist option"))
                    .Any(option => option.GetDomAttribute("value") == specialistValue));

            Select(SpecialistSelect, specialistValue, "Dr. De Vries");
            NavigateToMonth(date);

            return this;
        }

        public bool HasUnavailableIntervalAt(string time)
        {
            return new WebDriverWait(Driver, TestSettings.Timeout).Until(d =>
                d.FindElements(UnavailableIntervals).Any(interval =>
                    interval.Displayed &&
                    interval.Text.Contains("Niet beschikbaar", StringComparison.OrdinalIgnoreCase) &&
                    interval.Text.Contains(time)));
        }

        private void NavigateToMonth(DateTime date)
        {
            var targetMonth = date.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            var displayedMonth = new WebDriverWait(Driver, TestSettings.Timeout)
                .Until(d => d.FindElement(CalendarMonth).GetDomAttribute("data-month"));

            while (displayedMonth != targetMonth)
            {
                var previousDisplayedMonth = displayedMonth;
                var monthButton = string.CompareOrdinal(displayedMonth, targetMonth) < 0
                    ? NextMonth
                    : PreviousMonth;

                Driver.FindElement(monthButton).Click();

                displayedMonth = new WebDriverWait(Driver, TestSettings.Timeout).Until(d =>
                {
                    var currentMonth = d.FindElement(CalendarMonth).GetDomAttribute("data-month");
                    return currentMonth != previousDisplayedMonth ? currentMonth : null;
                });
            }
        }
    }
}
