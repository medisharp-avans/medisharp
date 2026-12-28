using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using Server.Tests.PageModels;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.EndToEnd.Users
{
    /// <summary>
    /// BEH-02 (account met rol aanmaken) en BEH-04 (deactiveren, niet verwijderen) door de echte client, API en testdatabase.
    /// Regels per geval (trigger, rollen, statuscodes) staan in Integration/UserManagementApiTests en UserDeletionTriggerTests.
    /// </summary>
    [TestClass]
    public class BEH_02_04_Tests : EndToEndTestBase
    {
        private const string Beheerder = "beheerder1@test.nl";
        private const string Patient = "jan.jansen@test.nl";
        private const string MsgWrongCredentials = "Ongeldig e-mailadres of wachtwoord.";

        protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

        private UsersPage LoginAsAdmin()
        {
            new LoginPage(Driver).LoginAs(Beheerder);
            return new UsersPage(Driver);
        }

        /// <summary>Ends the session in this browser, so another user can log in.</summary>
        private void LogOutLocally()
        {
            ((IJavaScriptExecutor)Driver).ExecuteScript("sessionStorage.clear(); localStorage.clear();");
            Driver.Manage().Cookies.DeleteAllCookies();
        }

        private static async Task<int> UserIdAsync(string email)
        {
            await using var db = TestDatabase.CreateDbContext();
            return await db.Users.Where(u => u.Email == email).Select(u => u.Id).SingleAsync();
        }

        [TestMethod, TestCategory("TC-BEH-02_1_1")]
        public void TC_BEH_02_1_1_NieuweMedewerker_KanInloggenMetRechtenVanRol()
        {
            var page = LoginAsAdmin().OpenCreate()
                .FillIn("Sanne", "de Wit", "sanne.dewit@test.nl", "Administratiemedewerker")
                .ClickSave();
            var password = page.TemporaryPasswordText;
            Assert.IsFalse(string.IsNullOrWhiteSpace(password));

            LogOutLocally();
            new LoginPage(Driver).LoginAs("sanne.dewit@test.nl", password);

            // De rechten van de rol: de declaraties wel, het gebruikersbeheer niet.
            new UsersPage(Driver).Navigate("declaraties");
            Driver.WaitForElement(By.CssSelector("[data-testid='claims-table'], [data-testid='claims-empty']"));
            new UsersPage(Driver).Navigate("gebruikers");
            Driver.WaitForUrl("/403");
        }

        [TestMethod, TestCategory("TC-BEH-02_2_1")]
        public async Task TC_BEH_02_2_1_ZonderRol_MeldtRolVerplichtEnMaaktGeenAccount()
        {
            var page = LoginAsAdmin().OpenCreate()
                .FillIn("Sanne", "de Wit", "zonder.rol@test.nl")
                .ClickSave();

            StringAssert.Contains(page.FormErrors, "Een rol is verplicht");
            await using var db = TestDatabase.CreateDbContext();
            Assert.IsFalse(await db.Users.AnyAsync(u => u.Email == "zonder.rol@test.nl"));
        }

        [TestMethod, TestCategory("TC-BEH-04_1_1")]
        public async Task TC_BEH_04_1_1_GedeactiveerdAccount_KanNietInloggenEnGegevensBlijven()
        {
            var patientId = await UserIdAsync(Patient);
            var page = LoginAsAdmin().Open();
            Assert.IsFalse(page.HasDeleteButton, "Er mag geen knop zijn om een account te verwijderen (AC-BEH-04_3).");

            page.ToggleAndConfirm(patientId);

            StringAssert.Contains(page.MessageText, "gegevens blijven bewaard");
            StringAssert.Contains(page.StatusOf(patientId), "Gedeactiveerd");

            LogOutLocally();
            var login = new LoginPage(Driver).Open();
            login.SubmitCredentials(Patient, TestDbInitializer.Password);
            Assert.AreEqual(MsgWrongCredentials, login.ErrorMessage);
            Assert.IsTrue(login.IsOnCredentialsStep);

            await using var db = TestDatabase.CreateDbContext();
            Assert.IsTrue(await db.Users.AnyAsync(u => u.Id == patientId && u.DeactivatedAt != null));
            Assert.IsTrue(await db.Patients.AnyAsync(p => p.UserId == patientId));
        }

        [TestMethod, TestCategory("TC-BEH-04_4_1")]
        public void TC_BEH_04_4_1_GeenBeheerder_KomtNietBijGebruikersbeheer()
        {
            new LoginPage(Driver).LoginAs(Patient);

            new UsersPage(Driver).Navigate("gebruikers");

            Driver.WaitForUrl("/403");
        }
    }
}
