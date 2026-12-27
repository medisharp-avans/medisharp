using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Claims
{
    /// <summary>The claims overview /declaraties (DEC-01): select claims and submit them as one batch.</summary>
    public class ClaimsPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By Table = TestId("claims-table");
        private static readonly By SubmitButton = TestId("claims-submit-batch");
        private static readonly By SubmitMessage = TestId("claims-submit-message");
        private static readonly By BlockedTooltip = By.Id("claims-submit-blocked");
        // BaseTooltip puts the tooltip and the button in one wrapper that takes focus while the button is disabled
        private static readonly By TooltipWrapper = By.CssSelector("[aria-describedby='claims-submit-blocked']");

        /// <summary>Opens /declaraties and waits until the claims are shown.</summary>
        public ClaimsPage Open()
        {
            Navigate("declaraties");
            Driver.WaitForElement(Table);
            return this;
        }

        /// <summary>Opens the details of a claim by clicking its row.</summary>
        public ClaimDetailsPage OpenClaim(int claimId)
        {
            Click(TestId($"claim-row-{claimId}"), $"declaratie {claimId} openen");

            Driver.WaitForElement(TestId("claim-details-dialog"));
            Driver.WaitForElement(TestId("claim-details-patient-name"));

            return new ClaimDetailsPage(Driver);
        }

        /// <summary>Ticks the checkbox of the claim.</summary>
        public ClaimsPage Select(int claimId)
        {
            Click(TestId($"claim-select-{claimId}"), $"declaratie {claimId} selecteren");
            return this;
        }

        /// <summary>
        /// Waits until the claim has no checkbox, which is the case for claims that are still to review,
        /// submitted or processed, and returns true. Returns false when the checkbox is still there after the timeout.
        /// </summary>
        public bool WaitUntilNotSelectable(int claimId)
        {
            var checkbox = TestId($"claim-select-{claimId}");
            try
            {
                new QuickWait(Driver, TestSettings.Timeout) { Message = $"Claim {claimId} still has a checkbox." }
                    .Until(d => d.FindElements(checkbox).Count == 0);
                return true;
            }
            catch (WebDriverTimeoutException)
            {
                return false;
            }
        }

        public bool IsSubmitEnabled => Driver.WaitForElement(SubmitButton).Enabled;

        /// <summary>Clicks "Batch indienen" and waits for the success or error message.</summary>
        public ClaimsPage SubmitBatch()
        {
            Click(SubmitButton, "Batch indienen");
            Driver.WaitForElement(SubmitMessage);
            return this;
        }

        public string Message { get { Driver.WaitForElement(SubmitMessage); return Driver.TextWhenFilled(SubmitMessage) ?? ""; } }

        public bool HasSuccessMessage => Driver.WaitForElement(SubmitMessage).GetDomAttribute("data-type") == "success";

        /// <summary>The status badge text of the claim, for example "Klaar om te versturen".</summary>
        public string StatusOf(int claimId) => Driver.WaitForElement(TestId($"claim-status-{claimId}")).Text;

        /// <summary>
        /// Focuses the disabled submit button with the keyboard (Tab) and returns the visible tooltip text,
        /// the way a keyboard user finds out why the batch cannot be submitted.
        /// Hover is not tested: headless Chrome reports no hover support, so the hover style (in @media (hover: hover)) never applies there.
        /// </summary>
        public string BlockedReasonViaKeyboard()
        {
            var wrapper = Driver.WaitForElement(TooltipWrapper);
            TestLog.Step("Focus the disabled submit button with the keyboard");
            // Tab from the element right before it: "Selectie wissen"
            Driver.WaitForElement(TestId("claims-clear-selection")).SendKeys(Keys.Tab);

            Assert.AreEqual(wrapper, Driver.SwitchTo().ActiveElement(), "The keyboard focus did not reach the disabled submit button.");
            return WaitForVisibleTooltip();
        }

        /// <summary>
        /// The tooltip is always on the page but transparent until hover or focus, and fades in with a CSS transition,
        /// so this waits until it is fully opaque instead of using WaitForElement (which only finds visible elements).
        /// </summary>
        private string WaitForVisibleTooltip()
        {
            var tooltip = Driver.FindElement(BlockedTooltip);
            new QuickWait(Driver, TestSettings.Timeout) { Message = "The tooltip did not become visible." }
                .Until(_ => tooltip.GetCssValue("opacity") == "1");
            return tooltip.Text;
        }
    }
}
