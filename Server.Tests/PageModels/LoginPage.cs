
using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace Server.Tests.PageModels
{
    /// <summary>
    /// Page model for the login page.
    /// </summary>
    public class LoginPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By EmailInput =
            By.CssSelector("[data-testid='login-email'] input");

        private static readonly By PasswordInput =
            By.CssSelector("[data-testid='login-password'] input");

        private static readonly By LoginButton =
            TestId("login-submit");

        /// <summary>
        /// Opens the login page.
        /// </summary>
        public void Open() => Navigate("login");

        /// <summary>
        /// Fills in the email address.
        /// </summary>
        public void EnterEmail(string email) =>
            Type(EmailInput, email, "email address");

        /// <summary>
        /// Fills in the password.
        /// </summary>
        public void EnterPassword(string password) =>
            Type(PasswordInput, password, "password");

        /// <summary>
        /// Clicks the login button.
        /// </summary>
        public void Submit() =>
            Click(LoginButton, "login button");

        /// <summary>
        /// Logs in with the given credentials.
        /// </summary>
        public void Login(string email, string password)
        {
            var oldToken = ((IJavaScriptExecutor)driver)
                .ExecuteScript("return sessionStorage.getItem('auth_token');") as string;

            EnterEmail(email);
            EnterPassword(password);
            Submit();

            WaitUntilLoggedIn(oldToken);
        }

        /// <summary>
        /// Waits until a new JWT is stored in session storage.
        /// </summary>
        public void WaitUntilLoggedIn(string? oldToken)
        {
            var wait = new WebDriverWait(driver, TimeSpan.FromSeconds(10));

            wait.Until(d =>
            {
                var token = ((IJavaScriptExecutor)d)
                    .ExecuteScript("return sessionStorage.getItem('auth_token');") as string;

                return !string.IsNullOrWhiteSpace(token) && token != oldToken;
            });
        }
    }
}
