using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using Server.Services;
using Server.Tests.PageModels;
using Server.Tests.PageModels.AuthPages;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;
using Server.Tests.TestDb.QueryHelpers;

namespace Server.Tests.Tests.EndToEnd
{
    [TestClass]
    public class BEH_03_Tests : EndToEndTestBase
    {
        private const string Patient = "jan.jansen@test.nl";
        private const string WrongPassword = "VerkeerdWachtwoord1!";
        private const string NewPassword = "NieuwWachtwoord1!";

        private const string MsgWrongCredentials = "Ongeldig e-mailadres of wachtwoord.";
        private static readonly string MsgLocked =
            $"Uw account is geblokkeerd na {AuthService.MaxFailedLogins} mislukte inlogpogingen. Stel een nieuw wachtwoord in om de blokkade op te heffen.";

        private LoginPage _login = null!;

        protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

        [TestInitialize]
        public void OpenLoginPage() => _login = new LoginPage(Driver).Open();

        [TestMethod, TestCategory("TC-BEH-03_1_1")]
        public async Task TC_BEH_03_1_1_LaatsteFoutePoging_BlokkeertAccountDirect()
        {
            // Arrange: one wrong password below the limit does not block the account yet
            for (var attempt = 1; attempt < AuthService.MaxFailedLogins; attempt++)
            {
                _login.SubmitCredentials(Patient, WrongPassword);
                Assert.AreEqual(MsgWrongCredentials, _login.ErrorMessage, $"Attempt {attempt}");
            }
            Assert.IsFalse(await LoginQueries.IsLockedOutAsync(Patient), "Blocked before the last allowed wrong password.");

            // Act
            _login.SubmitCredentials(Patient, WrongPassword);

            // Assert
            Assert.AreEqual(MsgLocked, _login.ErrorMessage);
            Assert.IsTrue(await LoginQueries.IsLockedOutAsync(Patient));
            Assert.IsTrue(_login.IsOnCredentialsStep);
            Assert.IsTrue(_login.HasResetPasswordButton, "The user is not shown how to lift the block.");
        }

        [TestMethod, TestCategory("TC-BEH-03_1_2")]
        public async Task TC_BEH_03_1_2_VolgendePoging_GeweigerdVoordatGegevensWordenGecontroleerd()
        {
            // Arrange
            await LoginQueries.SetLockedOutAsync(Patient, true);
            var mailsBefore = TestMailbox.Snapshot();

            // Act: the correct password
            _login.SubmitCredentials(Patient, TestDbInitializer.Password);

            // Assert: refused with the block message; the password was not checked, so no code and no counting
            Assert.AreEqual(MsgLocked, _login.ErrorMessage);
            Assert.IsTrue(_login.IsOnCredentialsStep);
            Assert.IsFalse(TestMailbox.HasMailTo(Patient, mailsBefore), "A login code was sent to a blocked account.");
            Assert.AreEqual(AuthService.MaxFailedLogins, await LoginQueries.FailedLoginAttemptsAsync(Patient), "The password of a blocked account was checked.");
        }

        [TestMethod, TestCategory("TC-BEH-03_1_3")]
        public async Task TC_BEH_03_1_3_JuistWachtwoordTussendoor_ZetTellerTerug()
        {
            // Arrange
            for (var attempt = 1; attempt < AuthService.MaxFailedLogins; attempt++)
                _login.SubmitCredentials(Patient, WrongPassword);

            // Act
            _login.RequestCode(Patient);

            // Assert: only wrong passwords in a row count
            Assert.AreEqual(0, await LoginQueries.FailedLoginAttemptsAsync(Patient));
            Assert.IsFalse(await LoginQueries.IsLockedOutAsync(Patient));
        }

        [TestMethod, TestCategory("TC-BEH-03_2_1")]
        public async Task TC_BEH_03_2_1_NieuwWachtwoord_HeftBlokkadeOpEnInloggenWerkt()
        {
            // Arrange: blocked by too many wrong passwords
            for (var attempt = 1; attempt <= AuthService.MaxFailedLogins; attempt++)
                _login.SubmitCredentials(Patient, WrongPassword);
            Assert.AreEqual(MsgLocked, _login.ErrorMessage);

            // Act: the user sets a new password himself, from the login page
            var forgot = _login.ClickResetPassword();
            Assert.AreEqual(Patient, forgot.EmailValue, "The email address of the login page is not filled in.");
            var link = forgot.RequestResetLink(Patient);
            new ResetPasswordPage(Driver).Open(link).SetNewPassword(NewPassword);

            // Assert: back on the login page, no longer blocked, and logging in with the new password works
            Assert.IsTrue(_login.IsOnLoginPage);
            Assert.AreEqual("Uw wachtwoord is gewijzigd. Log in met uw nieuwe wachtwoord.", _login.SuccessMessage);
            Assert.IsFalse(await LoginQueries.IsLockedOutAsync(Patient));
            Assert.AreEqual(0, await LoginQueries.FailedLoginAttemptsAsync(Patient));

            _login.LoginAs(Patient, NewPassword);
            Assert.AreEqual("Jan Jansen", new PortalHeader(Driver).OpenProfileMenu().UserNameText);
        }

        [TestMethod, TestCategory("TC-BEH-03_2_2")]
        public async Task TC_BEH_03_2_2_NaNieuwWachtwoord_WerktOudWachtwoordNietMeer()
        {
            // Arrange
            await LoginQueries.SetLockedOutAsync(Patient, true);
            var link = _login.ClickForgotPassword().RequestResetLink(Patient);
            new ResetPasswordPage(Driver).Open(link).SetNewPassword(NewPassword);

            // Act
            _login.SubmitCredentials(Patient, TestDbInitializer.Password);

            // Assert
            Assert.AreEqual(MsgWrongCredentials, _login.ErrorMessage);
            Assert.IsTrue(_login.IsOnCredentialsStep);
        }

        [TestMethod, TestCategory("TC-BEH-03_2_3")]
        public async Task TC_BEH_03_2_3_LinkTweedeKeerGebruikt_WordtGeweigerd()
        {
            // Arrange
            await LoginQueries.SetLockedOutAsync(Patient, true);
            var link = _login.ClickForgotPassword().RequestResetLink(Patient);
            new ResetPasswordPage(Driver).Open(link).SetNewPassword(NewPassword);

            // Act
            var reset = new ResetPasswordPage(Driver).Open(link);
            reset.SetNewPassword("NogEenWachtwoord2!");

            // Assert
            Assert.AreEqual("Deze link is ongeldig of verlopen. Vraag een nieuwe link aan.", reset.ErrorMessage);
            Assert.IsTrue(reset.CanRequestNewLink);
            _login.Open();
            _login.RequestCode(Patient, NewPassword);
        }

        [TestMethod, TestCategory("TC-BEH-03_2_4")]
        public async Task TC_BEH_03_2_4_WachtwoordenVerschillend_ToontVeldfoutEnBlijftGeblokkeerd()
        {
            // Arrange
            await LoginQueries.SetLockedOutAsync(Patient, true);
            var link = _login.ClickForgotPassword().RequestResetLink(Patient);
            var reset = new ResetPasswordPage(Driver).Open(link);

            // Act
            reset.SetNewPassword(NewPassword, "AnderWachtwoord1!");

            // Assert
            Assert.AreEqual("De wachtwoorden komen niet overeen.",
                Driver.FindElement(By.CssSelector("[data-testid='reset-confirmation'] p")).Text);
            Assert.IsTrue(await LoginQueries.IsLockedOutAsync(Patient));
        }

        [TestMethod, TestCategory("TC-BEH-03_2_5")]
        public void TC_BEH_03_2_5_OnbekendEmailadres_ToontDezelfdeBevestigingEnStuurtNiets()
        {
            // Arrange
            var forgot = _login.ClickForgotPassword();
            var mailsBefore = TestMailbox.Snapshot();

            // Act + Assert: the same confirmation, so nobody can find out which accounts exist
            Assert.ThrowsExactly<TimeoutException>(() => forgot.RequestResetLink("bestaat.niet@test.nl"));
            Assert.IsFalse(TestMailbox.HasMailTo("bestaat.niet@test.nl", mailsBefore));
        }

        [TestMethod, TestCategory("TC-BEH-03_3_1")]
        public async Task TC_BEH_03_3_1_GeblokkeerdTijdensSessie_DossierWordtGeweigerd()
        {
            // Arrange: logged in, then blocked (for example by wrong passwords on another device)
            _login.LoginAs(Patient);
            await LoginQueries.SetLockedOutAsync(Patient, true);

            // Act
            _login.Navigate("medisch-dossier");

            // Assert
            var locked = new AccountLockedPage(Driver).WaitUntilShown();
            StringAssert.Contains(locked.MessageText, "Uw account is geblokkeerd");
            Assert.IsNull(SessionItem("jwt_token"), "The session was not ended.");
        }

        [TestMethod, TestCategory("TC-BEH-03_3_2")]
        public async Task TC_BEH_03_3_2_GeblokkeerdePagina_LeidtNaarNieuwWachtwoord()
        {
            // Arrange
            _login.LoginAs(Patient);
            await LoginQueries.SetLockedOutAsync(Patient, true);
            _login.Navigate("medisch-dossier");
            var locked = new AccountLockedPage(Driver).WaitUntilShown();

            // Act
            var forgot = locked.ClickResetPassword();

            // Assert
            Assert.IsNotNull(forgot.RequestResetLink(Patient));
        }

        private string? SessionItem(string key) =>
            ((IJavaScriptExecutor)Driver).ExecuteScript("return sessionStorage.getItem(arguments[0]);", key) as string;
    }
}
