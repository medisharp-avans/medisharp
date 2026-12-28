using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;
using Server.Tests.Utils;

namespace Server.Tests.PageModels
{
    /// <summary>
    /// Page models of user management (BEH-02, BEH-04), only for the system administrator:
    /// /gebruikers (UsersView.vue) and /gebruikers/nieuw (UserFormView.vue).
    /// </summary>
    public class UsersPage(IWebDriver driver) : BasePage(driver)
    {
        private static readonly By Table = TestId("users-table");
        private static readonly By Message = TestId("users-message");
        private static readonly By ConfirmButton = TestId("users-confirm-confirm");

        // BaseInput puts the id on the input itself; SelectField puts the data-testid on the select
        private static readonly By FirstName = By.Id("user-first-name");
        private static readonly By LastName = By.Id("user-last-name");
        private static readonly By Email = By.Id("user-email");
        private static readonly By Role = TestId("user-role");
        private static readonly By Specialism = TestId("user-specialism");
        private static readonly By Save = TestId("user-save");
        private static readonly By FormMessage = TestId("user-form-message");
        private static readonly By TemporaryPassword = TestId("user-temporary-password");

        /// <summary>Opens /gebruikers and waits until the list is loaded.</summary>
        public UsersPage Open()
        {
            Navigate("gebruikers");
            Driver.WaitForElement(By.CssSelector("[data-testid='users-table'], [data-testid='users-empty']"));
            return this;
        }

        /// <summary>Opens /gebruikers/nieuw and waits for the form.</summary>
        public UsersPage OpenCreate()
        {
            Navigate("gebruikers/nieuw");
            Driver.WaitForElement(TestId("user-form"));
            return this;
        }

        /// <summary>Fills in the form for a new account; an empty role leaves the role unchosen.</summary>
        public UsersPage FillIn(string firstName, string lastName, string email, string role = "", string? specialism = null)
        {
            Type(FirstName, firstName, "voornaam");
            Type(LastName, lastName, "achternaam");
            Type(Email, email, "e-mailadres");
            if (role != "")
                Select(Role, role, "rol");
            if (specialism is not null)
                Select(Specialism, specialism, "specialisme");
            return this;
        }

        /// <summary>Clicks save and waits for the first password (after creating) or a message.</summary>
        public UsersPage ClickSave()
        {
            Click(Save, "opslaan");
            new WebDriverWait(Driver, TestSettings.Timeout).Until(_ =>
                Exists(TemporaryPassword) || Exists(FormMessage) || Driver.FindElements(By.CssSelector("[role='alert']")).Count > 0);
            return this;
        }

        /// <summary>The first password shown once after creating an account.</summary>
        public string TemporaryPasswordText => Driver.WaitForElement(TemporaryPassword).Text.Trim();

        /// <summary>All texts of field errors and form messages on the form.</summary>
        public string FormErrors =>
            string.Join(" ", Driver.FindElements(By.CssSelector("[role='alert']")).Select(e => e.Text));

        /// <summary>The status text in the row of this user, for example "Actief" or "Gedeactiveerd".</summary>
        public string StatusOf(int userId) => Driver.WaitForElement(TestId($"user-status-{userId}")).Text;

        /// <summary>Clicks Deactiveren (or Activeren) in the row and confirms in the dialog.</summary>
        public UsersPage ToggleAndConfirm(int userId)
        {
            Click(TestId($"user-toggle-{userId}"), $"(de)activeren gebruiker {userId}");
            Click(ConfirmButton, "bevestigen");
            Driver.WaitForElement(Message);
            return this;
        }

        public string MessageText => Driver.WaitForElement(Message).Text;

        public bool HasDeleteButton =>
            Driver.FindElements(By.CssSelector("button")).Any(b => b.Text.Contains("Verwijderen", StringComparison.OrdinalIgnoreCase));

        public bool IsTableShown => Exists(Table);
    }
}
