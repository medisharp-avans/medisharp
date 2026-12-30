using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.TestDb;
using Server.Tests.Utils;


namespace Server.Tests.PageModels.Users
{
    /// <summary>The login page: email and password, then the code from the email (PRI-03 and PRI-04).</summary>
    public class LoginPage(IWebDriver driver) : BasePage(driver)
    {
        // BaseInput puts the data-testid on its wrapper, so the input is found inside it
        private static readonly By EmailField = By.CssSelector("[data-testid='login-email'] input");
        private static readonly By PasswordField = By.CssSelector("[data-testid='login-password'] input");
        private static readonly By CodeField = By.CssSelector("[data-testid='login-code'] input");
        private static readonly By SubmitButton = TestId("login-submit");
        private static readonly By ResendButton = TestId("login-resend");
        private static readonly By ResetPasswordButton = TestId("login-reset-password");
        private static readonly By ForgotPasswordLink = TestId("login-forgot-password");
        private static readonly By SuccessBox = TestId("auth-success");
        private static readonly By ErrorBox = TestId("auth-error");
        private static readonly By Title = By.Id("auth-title");
        // The subtitle is the paragraph right after the title
        private static readonly By Subtitle = By.CssSelector("#auth-title + p");

        /// <summary>Logs in with both steps and waits until the app has left the login page.</summary>
        public void LoginAs(string email, string password = TestDbInitializer.Password)
        {
            Open();
            var code = RequestCode(email, password);
            SubmitCode(code);
            WaitUntilLoggedIn();
        }

        /// <summary>Opens /login (with an optional query, for example "?redirect=/afspraken") and waits for the form.</summary>
        public LoginPage Open(string query = "")
        {
            Navigate("login" + query);
            Driver.WaitForElement(EmailField);
            return this;
        }

        /// <summary>Step 1 with correct credentials: submits them and returns the code from the email.</summary>
        public string RequestCode(string email, string password = TestDbInitializer.Password)
        {
            var mailsBefore = TestMailbox.Snapshot();
            SubmitCredentials(email, password);
            Assert.IsTrue(IsOnCodeStep, $"The code step is not shown after logging in as {email}. Error: {ErrorMessage}");
            return TestMailbox.WaitForLoginCode(email, mailsBefore);
        }

        /// <summary>Step 1: types email and password, submits them and waits for the answer of the API.</summary>
        public void SubmitCredentials(string email, string password)
        {
            Type(EmailField, email, "e-mailadres");
            TypeSecret(PasswordField, password);
            SubmitAndWait("inloggen", d => Exists(CodeField));
        }

        /// <summary>Step 2: types the code, submits it and waits for the answer of the API.</summary>
        public void SubmitCode(string code)
        {
            TypeSecret(CodeField, code);
            SubmitAndWait("bevestigen", d => !IsOnLoginPage);
        }

        /// <summary>On the code step: requests a new code and returns it from the email.</summary>
        public string RequestNewCode(string email)
        {
            var mailsBefore = TestMailbox.Snapshot();
            Click(ResendButton, "nieuwe code aanvragen");
            Driver.WaitForElement(SuccessBox);
            return TestMailbox.WaitForLoginCode(email, mailsBefore);
        }

        /// <summary>Waits until the app has left the login page after a successful login.</summary>
        public void WaitUntilLoggedIn() =>
            new QuickWait(Driver, TestSettings.Timeout).Until(_ => !IsOnLoginPage);

        /// <summary>Shown after a blocked login (BEH-03): goes to the page to request a reset link.</summary>
        public ForgotPasswordPage ClickResetPassword()
        {
            Click(ResetPasswordButton, "nieuw wachtwoord instellen");
            return new ForgotPasswordPage(Driver).WaitUntilOpen();
        }

        /// <summary>The "Wachtwoord vergeten?" link under the form.</summary>
        public ForgotPasswordPage ClickForgotPassword()
        {
            Click(ForgotPasswordLink, "wachtwoord vergeten");
            return new ForgotPasswordPage(Driver).WaitUntilOpen();
        }

        public bool HasResetPasswordButton => Exists(ResetPasswordButton);

        /// <summary>The confirmation above the form, or null when there is none.</summary>
        public string? SuccessMessage
        {
            get
            {
                // The confirmation is a toast that slides in, so wait for it instead of reading it at once.
                try { Driver.WaitForElement(SuccessBox); }
                catch (WebDriverTimeoutException) { return null; }
                return Driver.TextWhenFilled(SuccessBox);
            }
        }

        public bool IsOnLoginPage => new Uri(Driver.Url).AbsolutePath.StartsWith("/login");
        public bool IsOnCredentialsStep => Exists(EmailField) && Exists(PasswordField) && !Exists(CodeField);
        public bool IsOnCodeStep => Exists(CodeField) && !Exists(EmailField);

        public string TitleText => Driver.WaitForElement(Title).Text;
        public string SubtitleText => Driver.WaitForElement(Subtitle).Text;

        /// <summary>The general error above the form, or null when there is none.</summary>
        public string? ErrorMessage => Driver.TextWhenFilled(ErrorBox);

        public string? EmailError => FieldError("login-email");
        public string? PasswordError => FieldError("login-password");
        public string? CodeError => FieldError("login-code");

        public string PasswordValue => Driver.FindElement(PasswordField).GetDomProperty("value") ?? "";
        public string CodeValue => Driver.FindElement(CodeField).GetDomProperty("value") ?? "";

        /// <summary>The error message under a field (BaseInput renders it as a paragraph), or null.</summary>
        private string? FieldError(string testId) =>
            Driver.FindElements(By.CssSelector($"[data-testid='{testId}'] p")).FirstOrDefault()?.Text;

        /// <summary>
        /// Clicks the submit button and waits until the answer is shown: the expected success,
        /// a (new) general error or a field error. An error that was already shown is first waited away,
        /// because the view removes it when it sends the next request.
        /// </summary>
        private void SubmitAndWait(string description, Func<IWebDriver, bool> success)
        {
            var oldError = Driver.FindElements(ErrorBox).FirstOrDefault();
            Click(SubmitButton, description);
            if (oldError != null)
                Driver.WaitForStaleness(oldError);

            new QuickWait(Driver, TestSettings.Timeout).Until(d =>
            {
                try
                {
                    return success(d)
                        || (Exists(ErrorBox) && d.FindElement(SubmitButton).Enabled)
                        || Exists(By.CssSelector("[data-testid^='login-'] p"));
                }
                catch (WebDriverException e) when (e.IsElementGone() || e is NoSuchElementException)
                {
                    return false; // The view is being replaced; try again
                }
            });
        }

        private void TypeSecret(By field, string text)
        {
            var input = Driver.WaitForElement(field);
            input.Clear();
            input.SendKeys(text);
        }
    }
}
