using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels.Users
{
    /// <summary>"Wachtwoord vergeten": request an email with a reset link (BEH-03).</summary>
    public class ForgotPasswordPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By EmailField = By.CssSelector("[data-testid='forgot-email'] input");
        private static readonly By SubmitButton = TestId("forgot-submit");
        private static readonly By SuccessBox = TestId("auth-success");
        private static readonly By ErrorBox = TestId("auth-error");

        public ForgotPasswordPage WaitUntilOpen()
        {
            Driver.WaitForUrl("/wachtwoord-vergeten");
            Driver.WaitForElement(EmailField);
            return this;
        }

        public string EmailValue => Driver.WaitForElement(EmailField).GetDomProperty("value") ?? "";

        /// <summary>Requests the link and returns the path of the link from the email.</summary>
        public string RequestResetLink(string email)
        {
            var mailsBefore = TestMailbox.Snapshot();
            Type(EmailField, email, "e-mailadres");
            Click(SubmitButton, "link versturen");
            // Wait for the confirmation itself: an error toast from the previous page (for example "account blocked")
            // stays visible after navigating here, so an error on screen does not mean the request was answered.
            try { new QuickWait(Driver, TestSettings.Timeout).Until(_ => Exists(SuccessBox)); }
            catch (WebDriverTimeoutException) { /* reported by the assertion below */ }
            Assert.IsTrue(Exists(SuccessBox), $"No confirmation after requesting a reset link. Error: {Driver.FindElements(ErrorBox).FirstOrDefault()?.Text}");
            return TestMailbox.WaitForPasswordResetLink(email, mailsBefore);
        }
    }

    /// <summary>"Nieuw wachtwoord instellen", opened via the link from the email (BEH-03).</summary>
    public class ResetPasswordPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By PasswordField = By.CssSelector("[data-testid='reset-password'] input");
        private static readonly By ConfirmationField = By.CssSelector("[data-testid='reset-confirmation'] input");
        private static readonly By SubmitButton = TestId("reset-submit");
        private static readonly By NewLinkButton = TestId("reset-request-new-link");
        private static readonly By ErrorBox = TestId("auth-error");

        /// <summary>Opens the link from the email, for example "wachtwoord-herstellen?token=...".</summary>
        public ResetPasswordPage Open(string link)
        {
            Navigate(link);
            new QuickWait(Driver, TestSettings.Timeout).Until(_ => Exists(PasswordField) || Exists(NewLinkButton));
            return this;
        }

        /// <summary>Types the new password twice and submits it; waits for the login page or an error.</summary>
        public void SetNewPassword(string password, string? confirmation = null)
        {
            Type(PasswordField, password, "nieuw wachtwoord");
            Type(ConfirmationField, confirmation ?? password, "herhaal nieuw wachtwoord");
            Click(SubmitButton, "wachtwoord opslaan");
            new QuickWait(Driver, TestSettings.Timeout).Until(_ =>
                new Uri(Driver.Url).AbsolutePath.StartsWith("/login")
                || Exists(ErrorBox)
                || Exists(By.CssSelector("[data-testid^='reset-'] p")));
        }

        public string? ErrorMessage => Driver.FindElements(ErrorBox).FirstOrDefault()?.Text;
        public bool CanRequestNewLink => Exists(NewLinkButton);
    }

    /// <summary>The page shown when the API refuses a request because the account is blocked (AC-BEH-03_3).</summary>
    public class AccountLockedPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By Message = TestId("account-locked-message");
        private static readonly By ResetButton = TestId("account-locked-reset");

        public bool IsShown => new Uri(Driver.Url).AbsolutePath.StartsWith("/account-geblokkeerd") && Exists(Message);

        public string MessageText => Driver.WaitForElement(Message).Text;

        /// <summary>Waits until the app has moved to the locked page.</summary>
        public AccountLockedPage WaitUntilShown()
        {
            Driver.WaitForUrl("/account-geblokkeerd");
            Driver.WaitForElement(Message);
            return this;
        }

        public ForgotPasswordPage ClickResetPassword()
        {
            Click(ResetButton, "nieuw wachtwoord instellen");
            return new ForgotPasswordPage(Driver).WaitUntilOpen();
        }
    }
}
