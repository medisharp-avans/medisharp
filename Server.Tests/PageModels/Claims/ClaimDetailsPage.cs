
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Claims
{
    /// <summary>The claim details dialog, including submitted amount corrections (DEC-05).</summary>
    public class ClaimDetailsPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By Dialog = TestId("claim-details-dialog");
        private static readonly By CloseButton = TestId("claim-dialog-close");
        private static readonly By PatientName = TestId("claim-details-patient-name");
        private static readonly By Status = TestId("claim-details-status");
        private static readonly By LinesTable = TestId("claim-details-lines-table");
        private static readonly By ErrorMessage = By.CssSelector(
            "[role='alert']");

        /// <summary>Checks whether the details dialog is visible.</summary>
        public bool IsOpen => Exists(Dialog);

        /// <summary>Returns the patient name shown in the dialog.</summary>
        public string Patient =>
            Driver.WaitForElement(PatientName).Text;

        /// <summary>Returns the claim status shown in the dialog.</summary>
        public string ClaimStatus =>
            Driver.WaitForElement(Status).Text;

        /// <summary>Checks whether the claim lines table is visible.</summary>
        public bool HasLines => Exists(LinesTable);

        /// <summary>Returns the submitted amount of a claim line.</summary>
        public string GetSubmittedAmount(int claimLineId)
        {
            return Driver.WaitForElement(
                TestId($"claim-details-submitted-amount-{claimLineId}")).Text;
        }

        /// <summary>Starts editing the submitted amount of a claim line.</summary>
        public void EditAmount(int claimLineId)
        {
            Click(
                TestId($"claim-details-amount-edit-{claimLineId}"),
                "bedrag aanpassen");

            Driver.WaitForElement(
                TestId($"claim-details-amount-input-{claimLineId}"));
        }

        /// <summary>Changes the submitted amount in the edit field.</summary>
        public void EnterAmount(int claimLineId, string amount)
        {
            // Not Type(): Clear() blurs the field, and leaving the field saves or closes the edit.
            TypeInSearch(
                TestId($"claim-details-amount-input-{claimLineId}"),
                amount,
                "nieuw ingediend bedrag");
        }

        /// <summary>Returns the current value in the amount input.</summary>
        public string GetAmountInputValue(int claimLineId)
        {
            return Driver.WaitForElement(
                TestId($"claim-details-amount-input-{claimLineId}"))
                .GetDomProperty("value") ?? "";
        }

        /// <summary>Saves the edited submitted amount with Enter and waits for the result.</summary>
        public void SaveAmount(int claimLineId)
        {
            TestLog.Step("Press Enter to save the amount");
            Driver.WaitForElement(TestId($"claim-details-amount-input-{claimLineId}")).SendKeys(Keys.Enter);

            var editButton = TestId($"claim-details-amount-edit-{claimLineId}");
            var errorPageTitle = TestId("error-page-title");

            // The dialog can re-render (or be replaced by the error page) between finding an element and reading
            // Displayed, which throws a stale element exception. Treat that as 'not yet' and poll again.
            var wait = new WebDriverWait(Driver, TestSettings.Timeout);
            wait.IgnoreExceptionTypes(typeof(StaleElementReferenceException));
            wait.Until(_ =>
                Driver.FindElements(editButton).Any(element => element.Displayed)
                || Driver.FindElements(ErrorMessage).Any(element => element.Displayed)
                || Driver.FindElements(errorPageTitle).Any(element => element.Displayed));
        }

        /// <summary>Cancels editing the submitted amount with Escape.</summary>
        public void CancelAmount(int claimLineId)
        {
            TestLog.Step("Press Escape to cancel the amount");
            Driver.WaitForElement(TestId($"claim-details-amount-input-{claimLineId}")).SendKeys(Keys.Escape);

            Driver.WaitForElement(
                TestId($"claim-details-amount-edit-{claimLineId}"));
        }

        /// <summary>Returns the currently visible validation or API error, if any.</summary>
        public string? ErrorText =>
            Driver.FindElements(ErrorMessage)
                .FirstOrDefault(element => element.Displayed)?.Text;

        /// <summary>Closes the claim details dialog.</summary>
        public void Close()
        {
            Click(CloseButton, "declaratiedetails sluiten");

            new WebDriverWait(Driver, TestSettings.Timeout)
                .Until(_ => !Driver.FindElements(Dialog).Any(element => element.Displayed));
        }
    }
}
