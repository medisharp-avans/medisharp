
using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using Server.Tests.PageModels;
using Server.Tests.PageModels.AuthPages;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.EndToEnd
{
    /// <summary>
    /// Smoke tests for the home page and role-based navigation.
    /// </summary>
    [TestClass]
    public class HomePageTests : EndToEndTestBase
    {
        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        private const string DeVriesEmail = "devries@test.nl";

        /// <summary>
        /// The home page opens and shows the main navigation.
        /// </summary>
        [TestMethod]
        public void HomePage_Opens_ShowsMainNavigation()
        {
            // Arrange
            new LoginPage(Driver).LoginAs(DeVriesEmail);

            // Assert
            Assert.IsTrue(
                Driver.WaitForElement(By.Id("main-navigation")).Displayed,
                "The main navigation is not shown.");

            // Every page has its own tab title (WCAG 2.4.2), set by the router.
            Assert.AreEqual("Home | MediSharp", Driver.Title);
        }

        /// <summary>
        /// A specialist can see the menu items that are available to specialists.
        /// </summary>
        [TestMethod]
        public void Navigation_Specialist_SeesAllowedMenuItems()
        {
            // Arrange
            new LoginPage(Driver).LoginAs(DeVriesEmail);

            // Assert
            AssertMenuItemVisible("Home");
            AssertMenuItemVisible("Afspraken");
            AssertMenuItemVisible("Eigen afspraak maken");
        }

        /// <summary>
        /// A specialist cannot see menu items that are restricted to other roles.
        /// </summary>
        [TestMethod]
        public void Navigation_Specialist_DoesNotSeeRestrictedMenuItems()
        {
            // Arrange
            new LoginPage(Driver).LoginAs(DeVriesEmail);

            // Assert
            AssertMenuItemNotVisible("Medisch Dossier");
            AssertMenuItemNotVisible("Verwijsbrieven");
            AssertMenuItemNotVisible("Onderzoeksuitslagen");
        }

        private void AssertMenuItemVisible(string menuItem)
        {
            var elements = Driver.FindElements(
                By.XPath($"//a[normalize-space(.)='{menuItem}']"));

            Assert.IsTrue(
                elements.Count > 0 && elements[0].Displayed,
                $"Menu item '{menuItem}' should be visible.");
        }

        private void AssertMenuItemNotVisible(string menuItem)
        {
            var elements = Driver.FindElements(
                By.XPath($"//a[normalize-space(.)='{menuItem}']"));

            Assert.AreEqual(
                0,
                elements.Count,
                $"Menu item '{menuItem}' should not be present.");
        }

        /// <summary>
        /// Page model for the home page.
        /// </summary>
        private sealed class HomePage(IWebDriver driver) : BasePage(driver);
    }
}
