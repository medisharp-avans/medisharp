
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels
{
    /// <summary>The claims overview page for administration employees (DEC-05).</summary>
    public class ClaimsPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By ClaimsTable = TestId("claims-table");
        private static readonly By LoadingMessage = TestId("claims-loading");
        private static readonly By EmptyMessage = TestId("claims-empty");

        /// <summary>Opens the claims overview and waits until it has loaded.</summary>
        public ClaimsPage Open()
        {
            Navigate("declaraties");
            WaitUntilLoaded();
            return this;
        }

        /// <summary>Waits until the claims overview has finished loading.</summary>
        public void WaitUntilLoaded()
        {
            var wait = new WebDriverWait(Driver, TestSettings.Timeout)
            {
                Message = "The claims overview was not loaded."
            };

            wait.Until(_ =>
                !Exists(LoadingMessage)
                && (Exists(ClaimsTable) || Exists(EmptyMessage)));
        }

        /// <summary>Checks whether the claims table is visible.</summary>
        public bool IsTableVisible => Exists(ClaimsTable);

        /// <summary>Checks whether the empty-state message is visible.</summary>
        public bool IsEmpty => Exists(EmptyMessage);

        /// <summary>Returns the visible text of a claim row.</summary>
        public string GetClaimRowText(int claimId)
        {
            var row = Driver.WaitForElement(TestId($"claim-row-{claimId}"));
            return row.Text;
        }

        /// <summary>Returns the status shown for a claim.</summary>
        public string GetClaimStatus(int claimId)
        {
            return Driver.WaitForElement(TestId($"claim-status-{claimId}")).Text;
        }

        /// <summary>Returns the total amount shown for a claim.</summary>
        public string GetClaimTotal(int claimId)
        {
            return Driver.WaitForElement(TestId($"claim-total-{claimId}")).Text;
        }

        /// <summary>Opens the details of a claim.</summary>
        public ClaimDetailsPage OpenClaim(int claimId)
        {
            Click(TestId($"claim-row-{claimId}"), "declaratie openen");
            Driver.WaitForElement(TestId("claim-details-dialog"));

            return new ClaimDetailsPage(Driver);
        }
    }
}
