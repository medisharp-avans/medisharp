using OpenQA.Selenium;
using Server.Tests.Utils;

namespace Server.Tests.PageModels
{
    /// <summary>The top bar of the portal with the profile menu (ids from AppHeader.vue).</summary>
    public class PortalHeader(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By ProfileButton = By.Id("profile-button");
        private static readonly By UserName = By.CssSelector("#profile-menu-user p");
        private static readonly By Role = By.Id("profile-menu-role");
        private static readonly By LogoutButton = By.Id("profile-menu-logout");

        /// <summary>Opens the profile menu (it is hidden until the profile button is clicked).</summary>
        public PortalHeader OpenProfileMenu()
        {
            Click(ProfileButton, "profielmenu");
            Driver.WaitForElement(LogoutButton);
            return this;
        }

        /// <summary>The name of the logged in user in the open profile menu.</summary>
        public string UserNameText => Driver.WaitForElement(UserName).Text;

        /// <summary>The role label of the logged in user in the open profile menu.</summary>
        public string RoleText => Driver.WaitForElement(Role).Text;

        /// <summary>Logs out via the profile menu and waits for the login page.</summary>
        public void Logout()
        {
            OpenProfileMenu();
            Click(LogoutButton, "uitloggen");
            Driver.WaitForUrl("/login");
        }
    }
}
