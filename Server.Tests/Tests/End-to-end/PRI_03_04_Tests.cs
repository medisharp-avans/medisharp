using Microsoft.EntityFrameworkCore;
using OpenQA.Selenium;
using Server.Tests.PageModels;
using Server.Tests.PageModels.AuthPages;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;
using Server.Tests.TestDb.QueryHelpers;

namespace Server.Tests.Tests.EndToEnd
{
    /// <summary>
    /// PRI-03 (inloggen met e-mailadres en wachtwoord) and PRI-04 (tweestapsverificatie met een code per e-mail),
    /// through the real client, API and test database. The code is read from the API's test mailbox.
    /// Cases that need a different clock (an expired code, an expired session) are covered by AuthServiceTests.
    /// </summary>
    [TestClass]
    public class PRI_03_04_Tests : EndToEndTestBase
    {
        private const string Medewerker = "medewerker.a@test.nl";
        private const string MedewerkerMasked = "m***@test.nl";
        private const string Patient = "jan.jansen@test.nl";

        private const string MsgWrongCredentials = "Ongeldig e-mailadres of wachtwoord.";
        private const string MsgWrongCode = "Onjuiste of verlopen verificatiecode.";

        private LoginPage _login = null!;

        [TestInitialize]
        public void OpenLoginPage() => _login = new LoginPage(Driver).Open();

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        // =========================================================
        // AC-PRI-03_1 – Inloggen met juiste gegevens start de tweede stap
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-03_1_1")]
        public async Task TC_PRI_03_1_1_JuisteGegevens_ToontCodestapEnIsNogNietIngelogd()
        {
            // Arrange
            var mailsBefore = TestMailbox.Snapshot();

            // Act
            _login.SubmitCredentials(Medewerker, TestDbInitializer.Password);

            // Assert
            Assert.IsTrue(_login.IsOnCodeStep, _login.ErrorMessage);
            Assert.AreEqual("Verificatiecode", _login.TitleText);
            StringAssert.Contains(_login.SubtitleText, MedewerkerMasked);
            Assert.IsFalse(_login.SubtitleText.Contains(Medewerker), "The full email address must not be shown.");
            Assert.IsTrue(_login.IsOnLoginPage, "The user left the login page before entering the code.");
            Assert.IsNull(StoredToken(), "A JWT was stored before the code was entered.");
            Assert.AreEqual(6, TestMailbox.WaitForLoginCode(Medewerker, mailsBefore).Length);
            Assert.IsNull(await LoginQueries.LastLoginAtAsync(Medewerker), "The login was recorded before the code was entered.");
        }

        // =========================================================
        // AC-PRI-03_2 – Verkeerde gegevens geven geen toegang en geen code
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-03_2_1")]
        public void TC_PRI_03_2_1_VerkeerdWachtwoord_ToontFoutmeldingEnStuurtGeenCode()
        {
            // Arrange
            var mailsBefore = TestMailbox.Snapshot();

            // Act
            _login.SubmitCredentials(Medewerker, "VerkeerdWachtwoord1!");

            // Assert
            Assert.AreEqual(MsgWrongCredentials, _login.ErrorMessage);
            Assert.IsTrue(_login.IsOnCredentialsStep);
            Assert.AreEqual("", _login.PasswordValue, "The password field must be emptied after a failed attempt.");
            Assert.IsFalse(TestMailbox.HasMailTo(Medewerker, mailsBefore), "A code was sent for a wrong password.");
            Assert.IsNull(StoredToken());
        }

        [TestMethod, TestCategory("TC-PRI-03_2_2")]
        public void TC_PRI_03_2_2_OnbekendEmailadres_ToontDezelfdeFoutmelding()
        {
            // Act
            _login.SubmitCredentials("bestaat.niet@test.nl", TestDbInitializer.Password);

            // Assert: the same message as a wrong password, so nobody can find out which accounts exist
            Assert.AreEqual(MsgWrongCredentials, _login.ErrorMessage);
            Assert.IsTrue(_login.IsOnCredentialsStep);
        }

        [TestMethod, TestCategory("TC-PRI-03_2_3")]
        public async Task TC_PRI_03_2_3_InactiefAccount_JuistWachtwoord_ToontFoutmelding()
        {
            // Arrange
            await LoginQueries.SetActiveAsync(Medewerker, false);
            var mailsBefore = TestMailbox.Snapshot();

            // Act
            _login.SubmitCredentials(Medewerker, TestDbInitializer.Password);

            // Assert
            Assert.AreEqual(MsgWrongCredentials, _login.ErrorMessage);
            Assert.IsTrue(_login.IsOnCredentialsStep);
            Assert.IsFalse(TestMailbox.HasMailTo(Medewerker, mailsBefore), "A code was sent to an inactive account.");
        }

        // =========================================================
        // AC-PRI-03_3 – Verplichte velden
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-03_3_1")]
        public void TC_PRI_03_3_1_LegeVelden_TonenVeldfoutenEnBlijvenOpInlogstap()
        {
            // Act
            _login.SubmitCredentials("", "");

            // Assert
            Assert.AreEqual("E-mailadres is verplicht.", _login.EmailError);
            Assert.AreEqual("Wachtwoord is verplicht.", _login.PasswordError);
            Assert.IsNull(_login.ErrorMessage);
            Assert.IsTrue(_login.IsOnCredentialsStep);
        }

        // =========================================================
        // AC-PRI-04_1 – Met de juiste code is de gebruiker ingelogd
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-04_1_1")]
        public async Task TC_PRI_04_1_1_JuisteCode_GebruikerIsIngelogdMetNaamEnRol()
        {
            // Arrange
            var code = _login.RequestCode(Medewerker);
            var before = DateTime.UtcNow.AddMinutes(-1);

            // Act
            _login.SubmitCode(code);

            // Assert
            Assert.IsFalse(_login.IsOnLoginPage, _login.ErrorMessage);
            Assert.AreEqual("/", new Uri(Driver.Url).AbsolutePath);
            Assert.IsNotNull(StoredToken(), "No JWT was stored after a correct code.");

            var header = new PortalHeader(Driver).OpenProfileMenu();
            Assert.AreEqual("Medewerker A", header.UserNameText);
            Assert.AreEqual("Ziekenhuismedewerker", header.RoleText);

            var lastLogin = await LoginQueries.LastLoginAtAsync(Medewerker);
            Assert.IsNotNull(lastLogin, "The login was not recorded.");
            Assert.IsTrue(lastLogin > before, $"LastLoginAt {lastLogin:o} is not the time of this login.");
            Assert.AreEqual(1, await LoginQueries.CountActiveSessionsAsync(Medewerker));
        }

        [TestMethod, TestCategory("TC-PRI-04_1_2")]
        public void TC_PRI_04_1_2_JuisteCode_MetRedirect_KomtOpGevraagdePagina()
        {
            // Arrange
            _login.Open("?redirect=/afspraken");
            var code = _login.RequestCode(Medewerker);

            // Act
            _login.SubmitCode(code);

            // Assert
            Assert.AreEqual("/afspraken", new Uri(Driver.Url).AbsolutePath);
        }

        [TestMethod, TestCategory("TC-PRI-04_1_3")]
        public void TC_PRI_04_1_3_JuisteCode_MetExterneRedirect_BlijftOpEigenSite()
        {
            // Arrange: an open redirect would send the user to another site right after logging in
            _login.Open("?redirect=//example.com/phishing");
            var code = _login.RequestCode(Medewerker);

            // Act
            _login.SubmitCode(code);

            // Assert
            var url = new Uri(Driver.Url);
            Assert.AreEqual(new Uri(TestSettings.ClientUrl).Authority, url.Authority);
            Assert.AreEqual("/", url.AbsolutePath);
        }

        [TestMethod, TestCategory("TC-PRI-04_1_4")]
        public void TC_PRI_04_1_4_AndereRol_PatientZietEigenNaamEnRol()
        {
            // Act
            _login.LoginAs(Patient);

            // Assert
            var header = new PortalHeader(Driver).OpenProfileMenu();
            Assert.AreEqual("Jan Jansen", header.UserNameText);
            Assert.AreEqual("Patiënt", header.RoleText);
        }

        // =========================================================
        // AC-PRI-04_2 – Een verkeerde code geeft geen toegang
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-04_2_1")]
        public async Task TC_PRI_04_2_1_VerkeerdeCode_ToontFoutmeldingEnBlijftUitgelogd()
        {
            // Arrange
            var code = _login.RequestCode(Medewerker);

            // Act
            _login.SubmitCode(OtherCode(code));

            // Assert
            Assert.AreEqual(MsgWrongCode, _login.ErrorMessage);
            Assert.IsTrue(_login.IsOnCodeStep);
            Assert.AreEqual("", _login.CodeValue, "The code field must be emptied after a wrong code.");
            Assert.IsNull(StoredToken());
            Assert.IsNull(await LoginQueries.LastLoginAtAsync(Medewerker));
            Assert.AreEqual(0, await LoginQueries.CountActiveSessionsAsync(Medewerker));
        }

        [TestMethod, TestCategory("TC-PRI-04_2_2")]
        public void TC_PRI_04_2_2_CodeNietZesCijfers_ToontVeldfout()
        {
            // Arrange
            _login.RequestCode(Medewerker);

            // Act
            _login.SubmitCode("12ab");

            // Assert
            Assert.AreEqual("Voer de 6-cijferige code in.", _login.CodeError);
            Assert.IsNull(_login.ErrorMessage);
            Assert.IsTrue(_login.IsOnCodeStep);
        }

        [TestMethod, TestCategory("TC-PRI-04_2_3")]
        public void TC_PRI_04_2_3_NaVijfFouteCodes_WerktJuisteCodeNietMeer()
        {
            // Arrange
            var code = _login.RequestCode(Medewerker);
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                _login.SubmitCode(OtherCode(code));
                Assert.AreEqual(MsgWrongCode, _login.ErrorMessage, $"Attempt {attempt}");
            }

            // Act
            _login.SubmitCode(code);

            // Assert: a code can not be guessed by trying many codes
            Assert.AreEqual(MsgWrongCode, _login.ErrorMessage);
            Assert.IsTrue(_login.IsOnLoginPage);
            Assert.IsNull(StoredToken());
        }

        [TestMethod, TestCategory("TC-PRI-04_2_4")]
        public void TC_PRI_04_2_4_NieuweCodeAangevraagd_OudeCodeWerktNietMaarNieuweWel()
        {
            // Arrange
            var oldCode = _login.RequestCode(Medewerker);
            var newCode = _login.RequestNewCode(Medewerker);
            Assert.IsTrue(_login.IsOnCodeStep);
            if (oldCode == newCode)
                Assert.Inconclusive("Both random codes are the same (1 in a million); run the test again.");

            // Act 1: the code of the first attempt
            _login.SubmitCode(oldCode);

            // Assert 1
            Assert.AreEqual(MsgWrongCode, _login.ErrorMessage);
            Assert.IsTrue(_login.IsOnCodeStep);

            // Act 2: the code of the new attempt
            _login.SubmitCode(newCode);

            // Assert 2
            Assert.IsFalse(_login.IsOnLoginPage, _login.ErrorMessage);
            Assert.IsNotNull(StoredToken());
        }

        // =========================================================
        // AC-PRI-04_3 – Uitloggen beëindigt de sessie
        // =========================================================

        [TestMethod, TestCategory("TC-PRI-04_3_1")]
        public async Task TC_PRI_04_3_1_Uitloggen_WistSessieInBrowserEnOpServer()
        {
            // Arrange
            _login.LoginAs(Medewerker);
            Assert.AreEqual(1, await LoginQueries.CountActiveSessionsAsync(Medewerker));

            // Act
            new PortalHeader(Driver).Logout();

            // Assert
            Assert.IsTrue(_login.IsOnCredentialsStep);
            Assert.IsNull(StoredToken());
            Assert.IsNull(StoredRefreshToken());
            Assert.AreEqual(0, await LoginQueries.CountActiveSessionsAsync(Medewerker),
                "The refresh token still works after logging out.");
        }

        // =========================================================
        // Helpers
        // =========================================================

        /// <summary>The JWT the client stored in sessionStorage, or null.</summary>
        private string? StoredToken() => SessionItem("jwt_token");

        /// <summary>The refresh token the client stored in sessionStorage, or null.</summary>
        private string? StoredRefreshToken() => SessionItem("refresh_token");

        private string? SessionItem(string key) =>
            ((IJavaScriptExecutor)Driver).ExecuteScript("return sessionStorage.getItem(arguments[0]);", key) as string;

        /// <summary>A 6-digit code that is surely wrong: the correct code with its last digit changed.</summary>
        private static string OtherCode(string code) => code[..5] + (char)('0' + (code[5] - '0' + 1) % 10);
    }
}
