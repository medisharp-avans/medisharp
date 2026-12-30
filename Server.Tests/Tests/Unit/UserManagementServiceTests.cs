using Microsoft.AspNetCore.Identity;
using Moq;
using Server.Exceptions;
using Server.Models;
using Server.Models.DTO.Requests;
using Server.Models.DTO.Responses;
using Server.Models.Enums;
using Server.Repositories.Interfaces.Privacy;
using Server.Repositories.Interfaces.Users;
using Server.Services;
using Server.Services.Interfaces;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Unit
{
    /// <summary>
    /// Business rules of user management by the system administrator (BEH-02, BEH-04), with the repositories mocked.
    /// The database side (the delete trigger, search) and the HTTP side (roles, status codes) have their own tests.
    /// </summary>
    [TestClass]
    [TestCategory("BEH-04")]
    [TestCategory("BEH-02")]
    public class UserManagementServiceTests : TestBase
    {
        private const int AdminId = 1;
        private static readonly DateTime Now = new(2027, 2, 1, 9, 30, 0, DateTimeKind.Utc);

        private Mock<IUserRepository> _users = null!;
        private Mock<IRefreshTokenRepository> _refreshTokens = null!;
        private Mock<IAuditService> _audit = null!;
        private Mock<ICurrentUserService> _currentUser = null!;
        private UserManagementService _sut = null!;
        private User? _added;

        [TestInitialize]
        public void Setup()
        {
            _users = new Mock<IUserRepository>();
            _refreshTokens = new Mock<IRefreshTokenRepository>();
            _audit = new Mock<IAuditService>();
            _currentUser = new Mock<ICurrentUserService>();
            _currentUser.Setup(c => c.Get()).Returns(new CurrentUser(AdminId, "beheerder@test.nl", UserRole.Systeembeheerder));
            _users.Setup(u => u.AddAsync(It.IsAny<User>())).Callback<User>(u => _added = u).Returns(Task.CompletedTask);

            _sut = new UserManagementService(_users.Object, _refreshTokens.Object, new PasswordHasher<User>(),
                _audit.Object, _currentUser.Object, FixedTimeProvider.AtUtc(Now));
        }

        private static CreateUserRequestDTO NewEmployee(UserRole? role = UserRole.Ziekenhuismedewerker, Specialism? specialism = null) => new()
        {
            FirstName = " Sanne ",
            LastName = " de Wit ",
            Email = " sanne.dewit@test.nl ",
            Role = role,
            Specialism = specialism,
        };

        private User Existing(int id, UserRole role = UserRole.Ziekenhuismedewerker, bool isActive = true)
        {
            var user = new User
            {
                Id = id, FirstName = "Piet", LastName = "Pietersen", Email = $"user{id}@test.nl",
                Role = role, DeactivatedAt = isActive ? null : Now.AddDays(-1), PasswordHash = "hash",
                PasswordResetTokenHash = "reset", PasswordResetTokenExpiresAt = Now.AddMinutes(10),
            };
            _users.Setup(u => u.GetWithRoleDetailsAsync(id)).ReturnsAsync(user);
            return user;
        }

        private static UpdateUserRequestDTO ChangeOf(User user, UserRole? role = null, string? email = null) => new()
        {
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = email ?? user.Email,
            Role = role ?? user.Role,
        };

        // ----- AC-BEH-02_1: account with a role -----

        [TestMethod]
        [TestCategory("AC-BEH-02_1")]
        public async Task Create_WithRole_SavesActiveAccountWithThatRoleAndAWorkingPassword()
        {
            var result = await _sut.CreateAsync(NewEmployee());

            Assert.IsNotNull(_added);
            Assert.AreEqual(UserRole.Ziekenhuismedewerker, _added.Role);
            Assert.IsTrue(_added.IsActive);
            Assert.AreEqual("Sanne", _added.FirstName);
            Assert.AreEqual("de Wit", _added.LastName);
            Assert.AreEqual("sanne.dewit@test.nl", _added.Email);
            _users.Verify(u => u.SaveChangesAsync(), Times.Once);

            // Only the hash is stored, and it matches the password the administrator sees once.
            Assert.AreEqual(TemporaryPassword.Length, result.TemporaryPassword.Length);
            Assert.AreNotEqual(result.TemporaryPassword, _added.PasswordHash);
            Assert.AreEqual(PasswordVerificationResult.Success,
                new PasswordHasher<User>().VerifyHashedPassword(_added, _added.PasswordHash, result.TemporaryPassword));
            Assert.AreEqual(UserRole.Ziekenhuismedewerker, result.User.Role);
        }

        [TestMethod]
        [TestCategory("AC-BEH-02_1")]
        public async Task Create_Specialist_GetsTheSpecialistRecordSoPlanningWorks()
        {
            await _sut.CreateAsync(NewEmployee(UserRole.Specialist, Specialism.Cardiologie));

            Assert.IsNotNull(_added?.SpecialistDetails);
            Assert.AreEqual(Specialism.Cardiologie, _added.SpecialistDetails.Specialism);
        }

        [TestMethod]
        [TestCategory("AC-BEH-02_1")]
        public async Task Create_GpAndAdministration_GetTheirRoleRecord()
        {
            await _sut.CreateAsync(NewEmployee(UserRole.Huisarts));
            Assert.IsNotNull(_added?.GeneralPractitionerDetails);

            await _sut.CreateAsync(NewEmployee(UserRole.Administratiemedewerker));
            Assert.IsNotNull(_added?.AdministrationEmployeeDetails);
        }

        [TestMethod]
        [TestCategory("AC-BEH-02_1")]
        public async Task Create_TwoAccounts_GetDifferentPasswords()
        {
            var first = await _sut.CreateAsync(NewEmployee());
            var second = await _sut.CreateAsync(NewEmployee());

            Assert.AreNotEqual(first.TemporaryPassword, second.TemporaryPassword);
        }

        // ----- AC-BEH-02_2: account without a role -----

        [TestMethod]
        [TestCategory("AC-BEH-02_2")]
        public async Task Create_WithoutRole_IsRefusedAndNothingIsSaved()
        {
            var error = await Assert.ThrowsAsync<ArgumentException>(() => _sut.CreateAsync(NewEmployee(role: null)));

            StringAssert.Contains(error.Message, "rol is verplicht");
            _users.Verify(u => u.AddAsync(It.IsAny<User>()), Times.Never);
            _users.Verify(u => u.SaveChangesAsync(), Times.Never);
        }

        [TestMethod]
        [TestCategory("AC-BEH-02_2")]
        public async Task Create_PatientRole_IsRefused()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => _sut.CreateAsync(NewEmployee(UserRole.Patient)));
            _users.Verify(u => u.SaveChangesAsync(), Times.Never);
        }

        [TestMethod]
        public async Task Create_SpecialistWithoutSpecialism_IsRefused()
        {
            await Assert.ThrowsAsync<ArgumentException>(() => _sut.CreateAsync(NewEmployee(UserRole.Specialist)));
            _users.Verify(u => u.SaveChangesAsync(), Times.Never);
        }

        [TestMethod]
        public async Task Create_EmailAlreadyInUse_IsRefused()
        {
            _users.Setup(u => u.EmailInUseAsync("sanne.dewit@test.nl", null)).ReturnsAsync(true);

            await Assert.ThrowsExactlyAsync<DuplicateEmailException>(() => _sut.CreateAsync(NewEmployee()));
            _users.Verify(u => u.SaveChangesAsync(), Times.Never);
        }

        // ----- AC-BEH-04_1: deactivate -----

        [TestMethod]
        [TestCategory("AC-BEH-04_1")]
        public async Task Deactivate_SetsInactiveEndsSessionsAndKeepsTheData()
        {
            var user = Existing(7, UserRole.Patient);
            user.PatientDetails = new Patient { Id = 3, Bsn = "999994396", UserId = 7 };

            var result = await _sut.DeactivateAsync(7);

            Assert.IsFalse(user.IsActive);
            Assert.AreEqual(Now, user.DeactivatedAt);
            Assert.IsNull(user.PasswordResetTokenHash, "An emailed reset link must stop working.");
            // Kept: the account itself, its name, email, password hash and its patient record.
            Assert.AreEqual("Piet", user.FirstName);
            Assert.AreEqual("user7@test.nl", user.Email);
            Assert.AreEqual("hash", user.PasswordHash);
            Assert.IsNotNull(user.PatientDetails);
            _users.Verify(u => u.Delete(It.IsAny<User>()), Times.Never);
            _users.Verify(u => u.SaveChangesAsync(), Times.Once);
            _refreshTokens.Verify(r => r.RevokeAllByUserAsync(7, Now), Times.Once);
            Assert.IsFalse(result.IsActive);
            Assert.AreEqual(DateTimeKind.Utc, result.DeactivatedAt!.Value.Kind);
        }

        [TestMethod]
        [TestCategory("AC-BEH-04_1")]
        public async Task Deactivate_AlreadyInactive_ChangesNothing()
        {
            var user = Existing(7, isActive: false);
            user.DeactivatedAt = Now.AddDays(-3);

            await _sut.DeactivateAsync(7);

            Assert.AreEqual(Now.AddDays(-3), user.DeactivatedAt);
            _users.Verify(u => u.SaveChangesAsync(), Times.Never);
        }

        [TestMethod]
        public async Task Deactivate_OwnAccount_IsRefused()
        {
            var admin = Existing(AdminId, UserRole.Systeembeheerder);

            await Assert.ThrowsAsync<InvalidOperationException>(() => _sut.DeactivateAsync(AdminId));
            Assert.IsTrue(admin.IsActive);
        }

        [TestMethod]
        public async Task Deactivate_UnknownUser_IsNotFound()
        {
            await Assert.ThrowsExactlyAsync<KeyNotFoundException>(() => _sut.DeactivateAsync(404));
        }

        [TestMethod]
        public async Task Activate_DeactivatedAccount_CanLogInAgain()
        {
            var user = Existing(7, isActive: false);
            user.DeactivatedAt = Now.AddDays(-3);

            var result = await _sut.ActivateAsync(7);

            Assert.IsTrue(user.IsActive);
            Assert.IsNull(user.DeactivatedAt);
            Assert.IsTrue(result.IsActive);
            _users.Verify(u => u.SaveChangesAsync(), Times.Once);
        }

        // ----- Changing an account -----

        [TestMethod]
        public async Task Update_ChangesNameEmailAndRole()
        {
            var user = Existing(7);
            var change = ChangeOf(user, UserRole.Huisarts, " nieuw@test.nl ");
            change.FirstName = " Pieter ";

            var result = await _sut.UpdateAsync(7, change);

            Assert.AreEqual("Pieter", user.FirstName);
            Assert.AreEqual("nieuw@test.nl", user.Email);
            Assert.AreEqual(UserRole.Huisarts, user.Role);
            Assert.IsNotNull(user.GeneralPractitionerDetails, "A new GP needs the GP record to make referrals.");
            Assert.AreEqual(UserRole.Huisarts, result.Role);
        }

        [TestMethod]
        public async Task Update_SpecialistKeepsRecordAndGetsNewSpecialism()
        {
            var user = Existing(7, UserRole.Specialist);
            var record = new Specialist { Id = 2, UserId = 7, Specialism = Specialism.KNO };
            user.SpecialistDetails = record;
            var change = ChangeOf(user);
            change.Specialism = Specialism.Dermatologie;

            await _sut.UpdateAsync(7, change);

            Assert.AreSame(record, user.SpecialistDetails, "Appointments refer to this record, so it must stay.");
            Assert.AreEqual(Specialism.Dermatologie, record.Specialism);
        }

        [TestMethod]
        public async Task Update_OwnRole_IsRefused()
        {
            var admin = Existing(AdminId, UserRole.Systeembeheerder);

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                _sut.UpdateAsync(AdminId, ChangeOf(admin, UserRole.Ziekenhuismedewerker)));
            Assert.AreEqual(UserRole.Systeembeheerder, admin.Role);
        }

        [TestMethod]
        public async Task Update_OwnName_IsAllowed()
        {
            var admin = Existing(AdminId, UserRole.Systeembeheerder);
            var change = ChangeOf(admin);
            change.LastName = "Beheerder";

            await _sut.UpdateAsync(AdminId, change);

            Assert.AreEqual("Beheerder", admin.LastName);
        }

        [TestMethod]
        [DataRow(UserRole.Patient, UserRole.Ziekenhuismedewerker)]
        [DataRow(UserRole.Ziekenhuismedewerker, UserRole.Patient)]
        public async Task Update_RoleToOrFromPatient_IsRefused(UserRole from, UserRole to)
        {
            var user = Existing(7, from);

            await Assert.ThrowsAsync<ArgumentException>(() => _sut.UpdateAsync(7, ChangeOf(user, to)));
            Assert.AreEqual(from, user.Role);
            _users.Verify(u => u.SaveChangesAsync(), Times.Never);
        }

        [TestMethod]
        public async Task Update_EmailOfAnotherAccount_IsRefused()
        {
            var user = Existing(7);
            _users.Setup(u => u.EmailInUseAsync("bezet@test.nl", 7)).ReturnsAsync(true);

            await Assert.ThrowsExactlyAsync<DuplicateEmailException>(() => _sut.UpdateAsync(7, ChangeOf(user, email: "bezet@test.nl")));
            Assert.AreEqual("user7@test.nl", user.Email);
        }

        [TestMethod]
        public async Task Update_SameEmailOtherCase_DoesNotCheckForDuplicates()
        {
            var user = Existing(7);

            await _sut.UpdateAsync(7, ChangeOf(user, email: "USER7@test.nl"));

            _users.Verify(u => u.EmailInUseAsync(It.IsAny<string>(), It.IsAny<int?>()), Times.Never);
            Assert.AreEqual("USER7@test.nl", user.Email);
        }

        // ----- Audit trail -----

        [TestMethod]
        public async Task GetPage_LogsTheViewWithoutTheSearchText()
        {
            _users.Setup(u => u.GetOverviewPageAsync(It.IsAny<UserQueryDTO>())).ReturnsAsync(([], 0));

            await _sut.GetPageAsync(new UserQueryDTO { Search = "Jansen", Role = UserRole.Patient, IsActive = false });

            _audit.Verify(a => a.LogViewAsync(nameof(User), null, null,
                It.Is<string>(d => d.Contains("rol Patient") && d.Contains("gedeactiveerd") && !d.Contains("Jansen"))), Times.Once);
        }

        [TestMethod]
        public async Task Get_PatientAccount_LogsTheViewOnThatPatient()
        {
            var user = Existing(7, UserRole.Patient);
            user.PatientDetails = new Patient { Id = 3, Bsn = "999994396", UserId = 7 };

            await _sut.GetAsync(7);

            _audit.Verify(a => a.LogViewAsync(nameof(User), "7", 3, null), Times.Once);
        }
    }
}
