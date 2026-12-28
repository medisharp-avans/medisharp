using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// User management through the real API pipeline (routing, [Authorize], validation, the session check and
    /// ApiExceptionHandler) on the test database: BEH-02 (create an account with a role) and BEH-04 (deactivate, never delete).
    /// Logging in goes through both real steps, with the code read from the email file the API writes.
    /// </summary>
    [TestClass]
    [TestCategory("Integration")]
    [TestCategory("BEH-04")]
    [TestCategory("BEH-02")]
    public class UserManagementApiTests : DatabaseTestBase
    {
        private const string UsersUrl = "/api/users";
        private const string PatientEmail = "jan.jansen@test.nl";

        private static readonly Regex LoginCode = new(@"verificatiecode is: (\d{6})", RegexOptions.Compiled);

        private string _mailDirectory = null!;
        private ReferralTestApi _api = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

        [TestInitialize]
        public async Task StartApiAsync()
        {
            _mailDirectory = Path.Combine(Path.GetTempPath(), "medisharp-beh04-" + Guid.NewGuid().ToString("N"));
            _api = await ReferralTestApi.StartAsync(settings: new Dictionary<string, string?>
            {
                ["SMTP:PickupDirectory"] = _mailDirectory,
            });
        }

        [TestCleanup]
        public async Task StopApiAsync()
        {
            await _api.DisposeAsync();
            if (Directory.Exists(_mailDirectory))
                Directory.Delete(_mailDirectory, recursive: true);
        }

        // ----- Helpers -----

        private async Task<int> UserIdAsync(string email) =>
            await DbContext.Users.AsNoTracking().Where(u => u.Email == email).Select(u => u.Id).SingleAsync();

        /// <summary>Password step only: the status code of POST /api/login.</summary>
        private async Task<HttpStatusCode> TryPasswordAsync(string email, string password)
        {
            using var client = _api.CreateClient();
            using var response = await client.PostAsJsonAsync("/api/login", new { email, password });
            return response.StatusCode;
        }

        /// <summary>Both login steps, with the code from the email. Returns the login answer.</summary>
        private async Task<LoginResponseDTO> LoginAsync(string email, string password)
        {
            using var client = _api.CreateClient();
            var before = MailFiles();

            using var challengeResponse = await client.PostAsJsonAsync("/api/login", new { email, password });
            Assert.AreEqual(HttpStatusCode.OK, challengeResponse.StatusCode, $"Password step for {email}.");
            var challenge = (await challengeResponse.Content.ReadFromJsonAsync<LoginChallengeDTO>())!;

            var mail = MailFiles().Except(before)
                .Select(file => File.ReadAllText(file).Replace("=\r\n", "").Replace("=3D", "="))
                .Single(text => text.Contains(email, StringComparison.OrdinalIgnoreCase));
            var code = LoginCode.Match(mail).Groups[1].Value;

            using var verify = await client.PostAsJsonAsync("/api/login/verify", new { challengeId = challenge.ChallengeId, code });
            Assert.AreEqual(HttpStatusCode.OK, verify.StatusCode, $"Code step for {email}.");
            return (await verify.Content.ReadFromJsonAsync<LoginResponseDTO>(JsonSerializerOptions.Web))!;
        }

        private HashSet<string> MailFiles() =>
            Directory.Exists(_mailDirectory) ? [.. Directory.GetFiles(_mailDirectory, "*.eml")] : [];

        private HttpClient ClientWithToken(string token)
        {
            var client = _api.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        private static object NewEmployee(string email, string? role, string? specialism = null) => new
        {
            firstName = "Sanne",
            lastName = "de Wit",
            email,
            role,
            specialism,
        };

        private async Task<CreatedUserDTO> CreateAsync(HttpClient admin, string email, string role, string? specialism = null)
        {
            using var response = await admin.PostAsJsonAsync(UsersUrl, NewEmployee(email, role, specialism));
            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<CreatedUserDTO>(JsonSerializerOptions.Web))!;
        }

        // ----- AC-BEH-02_1: account with a role -----

        [TestMethod]
        [TestCategory("AC-BEH-02_1")]
        public async Task CreatedEmployee_CanLogInAndHasTheRightsOfTheRole()
        {
            using var admin = _api.CreateClient(UserRole.Systeembeheerder);
            var created = await CreateAsync(admin, "nieuwe.administratie@test.nl", nameof(UserRole.Administratiemedewerker));

            Assert.AreEqual(UserRole.Administratiemedewerker, created.User.Role);
            Assert.IsTrue(created.User.IsActive);
            Assert.IsFalse(string.IsNullOrWhiteSpace(created.TemporaryPassword));

            var login = await LoginAsync("nieuwe.administratie@test.nl", created.TemporaryPassword);
            Assert.AreEqual(UserRole.Administratiemedewerker, login.User.Role);

            // The rights of the role: the administration may open the claims, and not the user management.
            using var employee = ClientWithToken(login.Token);
            using (var claims = await employee.GetAsync("/api/Claims"))
                Assert.AreEqual(HttpStatusCode.OK, claims.StatusCode);
            using (var users = await employee.GetAsync(UsersUrl))
                Assert.AreEqual(HttpStatusCode.Forbidden, users.StatusCode);

            // The record that claims need was made as well.
            Assert.IsTrue(await DbContext.AdministrationEmployee.AnyAsync(e => e.UserId == created.User.Id));
        }

        [TestMethod]
        [TestCategory("AC-BEH-02_1")]
        public async Task CreatedSpecialist_GetsSpecialistRecordWithSpecialism()
        {
            using var admin = _api.CreateClient(UserRole.Systeembeheerder);
            var created = await CreateAsync(admin, "nieuwe.specialist@test.nl", nameof(UserRole.Specialist), nameof(Specialism.Oogheelkunde));

            Assert.AreEqual(Specialism.Oogheelkunde, created.User.Specialism);
            var record = await DbContext.Specialists.AsNoTracking().SingleAsync(s => s.UserId == created.User.Id);
            Assert.AreEqual(Specialism.Oogheelkunde, record.Specialism);
        }

        [TestMethod]
        [TestCategory("AC-BEH-02_1")]
        public async Task Create_ResponseNeverContainsThePasswordHash()
        {
            using var admin = _api.CreateClient(UserRole.Systeembeheerder);
            using var response = await admin.PostAsJsonAsync(UsersUrl, NewEmployee("hash.check@test.nl", nameof(UserRole.Ziekenhuismedewerker)));
            var body = await response.Content.ReadAsStringAsync();

            Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);
            Assert.DoesNotContain("passwordHash", body, StringComparison.OrdinalIgnoreCase);
            var stored = await DbContext.Users.AsNoTracking().SingleAsync(u => u.Email == "hash.check@test.nl");
            Assert.DoesNotContain(stored.PasswordHash, body);
        }

        // ----- AC-BEH-02_2: account without a role -----

        [TestMethod]
        [TestCategory("AC-BEH-02_2")]
        [DataRow(null)]
        [DataRow("")]
        public async Task CreateWithoutRole_SaysRoleIsRequiredAndCreatesNoAccount(string? role)
        {
            using var admin = _api.CreateClient(UserRole.Systeembeheerder);
            var before = await DbContext.Users.CountAsync();

            using var response = await admin.PostAsJsonAsync(UsersUrl, NewEmployee("zonder.rol@test.nl", role));

            Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
            if (role is null)
                StringAssert.Contains(await response.Content.ReadAsStringAsync(), "rol is verplicht");
            Assert.AreEqual(before, await DbContext.Users.CountAsync());
            Assert.IsFalse(await DbContext.Users.AnyAsync(u => u.Email == "zonder.rol@test.nl"));
        }

        [TestMethod]
        public async Task CreateWithEmailOfADeactivatedAccount_IsAConflict()
        {
            using var admin = _api.CreateClient(UserRole.Systeembeheerder);
            using (var deactivate = await admin.PostAsync($"{UsersUrl}/{await UserIdAsync(PatientEmail)}/deactivate", null))
                Assert.AreEqual(HttpStatusCode.OK, deactivate.StatusCode);

            using var response = await admin.PostAsJsonAsync(UsersUrl, NewEmployee(PatientEmail.ToUpperInvariant(), nameof(UserRole.Huisarts)));

            Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
            StringAssert.Contains(await response.Content.ReadAsStringAsync(), "e-mailadres");
        }

        // ----- AC-BEH-04_1: deactivate -----

        [TestMethod]
        [TestCategory("AC-BEH-04_1")]
        public async Task DeactivatedUser_CannotLogInAndOpenSessionStopsButDataIsKept()
        {
            var session = await LoginAsync(PatientEmail, TestDbInitializer.Password);
            var userId = await UserIdAsync(PatientEmail);
            var patient = await DbContext.Patients.AsNoTracking().SingleAsync(p => p.UserId == userId);
            var referrals = await DbContext.Referrals.CountAsync(r => r.PatientId == patient.Id);
            Assert.IsGreaterThan(0, referrals, "The seed must give this patient data to keep.");

            using var admin = _api.CreateClient(UserRole.Systeembeheerder);
            using var response = await admin.PostAsync($"{UsersUrl}/{userId}/deactivate", null);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

            // No login any more: same answer as a wrong password, so it does not reveal the account.
            Assert.AreEqual(HttpStatusCode.Unauthorized, await TryPasswordAsync(PatientEmail, TestDbInitializer.Password));

            // The JWT of the open session is refused at once, and the session cannot be extended.
            using (var me = ClientWithToken(session.Token))
            using (var meResponse = await me.GetAsync("/api/me"))
                Assert.AreEqual(HttpStatusCode.Unauthorized, meResponse.StatusCode);
            using (var refreshClient = _api.CreateClient())
            using (var refresh = await refreshClient.PostAsJsonAsync("/api/login/refresh", new { refreshToken = session.RefreshToken }))
                Assert.AreEqual(HttpStatusCode.Unauthorized, refresh.StatusCode);

            // Everything is kept: the account, the patient record and its referrals.
            var stored = await DbContext.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
            Assert.IsFalse(stored.IsActive);
            Assert.IsNotNull(stored.DeactivatedAt);
            Assert.AreEqual("Jan", stored.FirstName);
            Assert.IsTrue(await DbContext.Patients.AnyAsync(p => p.Id == patient.Id && p.UserId == userId));
            Assert.AreEqual(referrals, await DbContext.Referrals.CountAsync(r => r.PatientId == patient.Id));
            Assert.IsTrue(await DbContext.RefreshTokens.Where(t => t.UserId == userId).AllAsync(t => t.RevokedAt != null));
        }

        [TestMethod]
        [TestCategory("AC-BEH-04_1")]
        public async Task ReactivatedUser_CanLogInAgain()
        {
            var userId = await UserIdAsync(PatientEmail);
            using var admin = _api.CreateClient(UserRole.Systeembeheerder);
            (await admin.PostAsync($"{UsersUrl}/{userId}/deactivate", null)).Dispose();

            using var response = await admin.PostAsync($"{UsersUrl}/{userId}/activate", null);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.AreEqual(HttpStatusCode.OK, await TryPasswordAsync(PatientEmail, TestDbInitializer.Password));
        }

        [TestMethod]
        public async Task Overview_ShowsDeactivatedAccountsTooAndFilters()
        {
            var userId = await UserIdAsync(PatientEmail);
            using var admin = _api.CreateClient(UserRole.Systeembeheerder);
            (await admin.PostAsync($"{UsersUrl}/{userId}/deactivate", null)).Dispose();

            var inactive = await admin.GetFromJsonAsync<JsonElement>($"{UsersUrl}?isActive=false");
            var all = await admin.GetFromJsonAsync<JsonElement>($"{UsersUrl}?search=jansen");

            Assert.AreEqual(1, inactive.GetProperty("totalCount").GetInt32());
            Assert.AreEqual(userId, inactive.GetProperty("items")[0].GetProperty("id").GetInt32());
            Assert.AreEqual(1, all.GetProperty("totalCount").GetInt32());
            Assert.IsFalse(all.GetProperty("items")[0].GetProperty("isActive").GetBoolean());
        }

        // ----- AC-BEH-04_2 and AC-BEH-04_3: an account cannot be removed -----

        [TestMethod]
        [TestCategory("AC-BEH-04_3")]
        public async Task AdministratorCannotDeleteAnAccountThroughTheApi()
        {
            var userId = await UserIdAsync(PatientEmail);
            using var admin = _api.CreateClient(UserRole.Systeembeheerder);

            using var response = await admin.DeleteAsync($"{UsersUrl}/{userId}");

            Assert.AreEqual(HttpStatusCode.MethodNotAllowed, response.StatusCode);
            Assert.IsTrue(await DbContext.Users.AnyAsync(u => u.Id == userId && u.DeactivatedAt == null));
        }

        [TestMethod]
        [TestCategory("AC-BEH-04_2")]
        public async Task PatientCannotCloseOwnAccount()
        {
            var userId = await UserIdAsync(PatientEmail);
            using var patient = _api.CreateClient(UserRole.Patient, userId);

            using (var delete = await patient.DeleteAsync($"{UsersUrl}/{userId}"))
                Assert.AreNotEqual(HttpStatusCode.OK, delete.StatusCode);
            using (var deactivate = await patient.PostAsync($"{UsersUrl}/{userId}/deactivate", null))
                Assert.AreEqual(HttpStatusCode.Forbidden, deactivate.StatusCode);
            using (var me = await patient.DeleteAsync("/api/me"))
                Assert.AreNotEqual(HttpStatusCode.OK, me.StatusCode);

            Assert.IsTrue(await DbContext.Users.AnyAsync(u => u.Id == userId && u.DeactivatedAt == null));
        }

        // ----- AC-BEH-04_4: only an administrator -----

        [TestMethod]
        [TestCategory("AC-BEH-04_4")]
        [DataRow(UserRole.Patient)]
        [DataRow(UserRole.Huisarts)]
        [DataRow(UserRole.Specialist)]
        [DataRow(UserRole.Ziekenhuismedewerker)]
        public async Task NonAdministrator_IsRefused(UserRole role)
        {
            var userId = await UserIdAsync(PatientEmail);
            using var client = _api.CreateClient(role);

            using (var deactivate = await client.PostAsync($"{UsersUrl}/{userId}/deactivate", null))
                Assert.AreEqual(HttpStatusCode.Forbidden, deactivate.StatusCode);
            using (var list = await client.GetAsync(UsersUrl))
                Assert.AreEqual(HttpStatusCode.Forbidden, list.StatusCode);
            using (var create = await client.PostAsJsonAsync(UsersUrl, NewEmployee("stiekem@test.nl", nameof(UserRole.Systeembeheerder))))
                Assert.AreEqual(HttpStatusCode.Forbidden, create.StatusCode);

            Assert.IsTrue(await DbContext.Users.AnyAsync(u => u.Id == userId && u.DeactivatedAt == null));
            Assert.IsFalse(await DbContext.Users.AnyAsync(u => u.Email == "stiekem@test.nl"));
        }

        [TestMethod]
        [TestCategory("AC-BEH-04_4")]
        public async Task NotLoggedIn_IsRefused()
        {
            using var anonymous = _api.CreateClient();

            using var response = await anonymous.PostAsync($"{UsersUrl}/{await UserIdAsync(PatientEmail)}/deactivate", null);

            Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [TestMethod]
        public async Task AdministratorCannotDeactivateOwnAccount()
        {
            var adminId = await UserIdAsync("beheerder1@test.nl");
            using var admin = _api.CreateClient(UserRole.Systeembeheerder, adminId);

            using var response = await admin.PostAsync($"{UsersUrl}/{adminId}/deactivate", null);

            Assert.AreEqual(HttpStatusCode.Conflict, response.StatusCode);
            Assert.IsTrue(await DbContext.Users.AnyAsync(u => u.Id == adminId && u.DeactivatedAt == null));
        }

        // ----- Changing a role ends the rights of the old role at once -----

        [TestMethod]
        public async Task RoleChange_OldJwtIsRefusedAndRefreshGivesTheNewRole()
        {
            var specialistEmail = "devries@test.nl";
            var session = await LoginAsync(specialistEmail, TestDbInitializer.Password);
            var userId = await UserIdAsync(specialistEmail);

            using var admin = _api.CreateClient(UserRole.Systeembeheerder);
            using var update = await admin.PutAsJsonAsync($"{UsersUrl}/{userId}", new
            {
                firstName = "Dr.", lastName = "De Vries", email = specialistEmail, role = nameof(UserRole.Ziekenhuismedewerker),
            });
            Assert.AreEqual(HttpStatusCode.OK, update.StatusCode, await update.Content.ReadAsStringAsync());

            using (var old = ClientWithToken(session.Token))
            using (var me = await old.GetAsync("/api/me"))
                Assert.AreEqual(HttpStatusCode.Unauthorized, me.StatusCode, "The JWT still says Specialist.");

            using var refreshClient = _api.CreateClient();
            using var refresh = await refreshClient.PostAsJsonAsync("/api/login/refresh", new { refreshToken = session.RefreshToken });
            Assert.AreEqual(HttpStatusCode.OK, refresh.StatusCode);
            var renewed = (await refresh.Content.ReadFromJsonAsync<LoginResponseDTO>(JsonSerializerOptions.Web))!;
            Assert.AreEqual(UserRole.Ziekenhuismedewerker, renewed.User.Role);

            // The specialist record stays: appointments of this doctor still refer to it.
            Assert.IsTrue(await DbContext.Specialists.AnyAsync(s => s.UserId == userId));
        }

        [TestMethod]
        public async Task UnknownUser_IsNotFound()
        {
            using var admin = _api.CreateClient(UserRole.Systeembeheerder);

            using var response = await admin.GetAsync($"{UsersUrl}/999999");

            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
        }
    }
}
