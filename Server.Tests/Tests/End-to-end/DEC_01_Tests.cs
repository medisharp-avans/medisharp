using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using Server.Tests.PageModels;
using Server.Tests.PageModels.ClaimPages;
using Server.Tests.PageModels.AuthPages;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.EndToEnd
{
    /// <summary>
    /// End-to-end tests of DEC-01 (declaratie indienen) through the claims overview in the browser.
    /// The service rules themselves are covered by ClaimSubmissionTests; these tests check that the screen,
    /// the API and the database work together. Each test has the TC number of document "Testcases - DEC" as category.
    /// </summary>
    [TestClass]
    [TestCategory("DEC-01")]
    public class DEC_01_Tests : EndToEndTestBase
    {
        private const string GpEmail = "visser@test.nl";

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new DecTestDataInitializer().SeedAsync;
        }

        private ClaimsPage OpenClaimsAsStaff()
        {
            new LoginPage(Driver).LoginAs(DecTestDataInitializer.StaffEmail);
            new PortalNavigation(Driver).GoToClaims();
            return new ClaimsPage(Driver).Open();
        }

        // =========================================================
        // AC-DEC-01_3 – Only the administration submits claims
        // =========================================================

        [TestMethod, TestCategory("TC-DEC-01_3_1")]
        public async Task TC_DEC_01_3_1_Administratiemedewerker_DientDeclaratieIn_DeclaratieIsIngediend()
        {
            var claimId = await DecClaimsQueries.ClaimIdAsync(DecTestDataInitializer.ReadyPolicy1);
            var page = OpenClaimsAsStaff();

            page.Select(claimId).SubmitBatch();

            Assert.IsTrue(page.HasSuccessMessage, page.Message);
            var batchId = await DecClaimsQueries.BatchIdAsync(DecTestDataInitializer.ReadyPolicy1);
            Assert.AreEqual($"Batch {batchId} met 1 declaratie ingediend bij de verzekeraar.", page.Message);
            Assert.IsTrue(await DecClaimsQueries.IsSubmittedAsync(DecTestDataInitializer.ReadyPolicy1));
        }

        [TestMethod, TestCategory("TC-DEC-01_3_2")]
        public void TC_DEC_01_3_2_Huisarts_ZietGeenIndienfunctie_KrijgtGeenToegang()
        {
            new LoginPage(Driver).LoginAs(GpEmail);

            Assert.IsFalse(new PortalNavigation(Driver).HasClaimsLink, "A general practitioner sees Declaraties in the menu.");

            new ClaimsPage(Driver).Navigate("declaraties");
            Driver.WaitForUrl("/403");
            Assert.IsFalse(Driver.FindElements(By.CssSelector("[data-testid='claims-submit-batch']")).Any(),
                "A general practitioner can reach the submit button.");
        }

        // =========================================================
        // AC-DEC-01_5 – Claims are submitted in batches
        // =========================================================

        [TestMethod, TestCategory("TC-DEC-01_5_1")]
        public async Task TC_DEC_01_5_1_TweeKlaarstaandeDeclaraties_AlsEenBatchIngediend()
        {
            var first = await DecClaimsQueries.ClaimIdAsync(DecTestDataInitializer.ReadyPolicy1);
            var second = await DecClaimsQueries.ClaimIdAsync(DecTestDataInitializer.ReadyPolicy2);
            var page = OpenClaimsAsStaff();

            page.Select(first).Select(second).SubmitBatch();

            Assert.IsTrue(page.HasSuccessMessage, page.Message);
            StringAssert.Contains(page.Message, "met 2 declaraties ingediend bij de verzekeraar.");
            Assert.AreEqual(1, await DecClaimsQueries.CountBatchesAsync());
            Assert.AreEqual(
                await DecClaimsQueries.BatchIdAsync(DecTestDataInitializer.ReadyPolicy1),
                await DecClaimsQueries.BatchIdAsync(DecTestDataInitializer.ReadyPolicy2));
        }

        [TestMethod, TestCategory("TC-DEC-01_5_4")]
        public async Task TC_DEC_01_5_4_OngecontroleerdeDeclaratie_KanNietWordenGeselecteerd()
        {
            var ready = await DecClaimsQueries.ClaimIdAsync(DecTestDataInitializer.ReadyPolicy1);
            var toReview = await DecClaimsQueries.ClaimIdAsync(DecTestDataInitializer.ToReviewPolicy);
            var page = OpenClaimsAsStaff();

            Assert.IsTrue(page.WaitUntilNotSelectable(toReview), "A claim that is still to review has a checkbox.");

            // The claims that are ready can still be selected and submitted.
            page.Select(ready);
            Assert.IsTrue(page.IsSubmitEnabled, "Batch indienen is disabled for a claim that is ready to send.");
            Assert.AreEqual(0, await DecClaimsQueries.CountBatchesAsync());
        }

        // =========================================================
        // AC-DEC-01_6 – Status of submitted claims
        // =========================================================

        [TestMethod, TestCategory("TC-DEC-01_6_3")]
        public async Task TC_DEC_01_6_3_IngediendeDeclaratie_KanNietMeerWordenGeselecteerd()
        {
            var claimId = await DecClaimsQueries.ClaimIdAsync(DecTestDataInitializer.ReadyPolicy1);
            var page = OpenClaimsAsStaff();
            page.Select(claimId).SubmitBatch();
            Assert.IsTrue(page.HasSuccessMessage, page.Message);

            // After the list reloads the claim is submitted, so it has no checkbox and cannot go into a second batch.
            Assert.IsTrue(page.WaitUntilNotSelectable(claimId), "A claim that was already submitted still has a checkbox.");
            Assert.AreEqual(1, await DecClaimsQueries.CountBatchesAsync());
        }
    }
}
