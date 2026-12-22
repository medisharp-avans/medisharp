using Microsoft.AspNetCore.Authorization;
using Moq;
using Server.Controllers;
using Server.Repositories.InterFaces;
using Server.Services;
using Server.Services.InterFaces;

namespace Server.Tests.Tests.Unit.Privacy
{
    /// <summary>Unit tests of the audit service and the access rule of the audit trail (PRI-02).</summary>
    [TestClass]
    public class AuditServiceTests
    {
        private static readonly CurrentUser Admin = new(10, "beheerder1@test.nl", UserRole.Systeembeheerder);

        private Mock<IAuditLogRepository> _repositoryMock = null!;
        private Mock<ICurrentUserService> _currentUserMock = null!;
        private AuditService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IAuditLogRepository>();
            _repositoryMock
                .Setup(r => r.SearchAsync(It.IsAny<AuditLogQueryDTO>()))
                .ReturnsAsync((new List<AuditLog>(), 0));
            _currentUserMock = new Mock<ICurrentUserService>();
            _currentUserMock.Setup(c => c.Get()).Returns(Admin);
            _sut = new AuditService(_repositoryMock.Object, _currentUserMock.Object, TimeProvider.System);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_1")]
        public async Task LogViewAsync_RecordsUserRolePatientAndView()
        {
            await _sut.LogViewAsync(nameof(Patient), "7", 7, "Dossier");

            _repositoryMock.Verify(r => r.AddAsync(It.Is<AuditLog>(a =>
                a.UserId == Admin.UserId && a.UserEmail == Admin.Email && a.UserRole == Admin.Role
                && a.Action == AuditAction.Inzien && a.EntityType == nameof(Patient)
                && a.EntityId == "7" && a.PatientId == 7 && a.Details == "Dossier")), Times.Once);
        }

        [TestMethod]
        public async Task LogViewAsync_WithoutLoggedInUser_Throws()
        {
            _currentUserMock.Setup(c => c.Get()).Returns((CurrentUser?)null);

            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _sut.LogViewAsync(nameof(Patient)));
            _repositoryMock.Verify(r => r.AddAsync(It.IsAny<AuditLog>()), Times.Never);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_3")]
        public async Task GetLogsAsync_LogsTheViewBeforeSearching()
        {
            var calls = new List<string>();
            _repositoryMock.Setup(r => r.AddAsync(It.IsAny<AuditLog>())).Callback(() => calls.Add("log")).Returns(Task.CompletedTask);
            _repositoryMock.Setup(r => r.SearchAsync(It.IsAny<AuditLogQueryDTO>()))
                .Callback(() => calls.Add("search")).ReturnsAsync((new List<AuditLog>(), 0));

            await _sut.GetLogsAsync(new AuditLogQueryDTO { PatientId = 3, Action = AuditAction.Wijzigen });

            CollectionAssert.AreEqual(new[] { "log", "search" }, calls);
            _repositoryMock.Verify(r => r.AddAsync(It.Is<AuditLog>(a =>
                a.Action == AuditAction.Inzien && a.EntityType == nameof(AuditLog) && a.PatientId == 3
                && a.Details!.Contains("patiënt 3") && a.Details.Contains("actie Wijzigen"))), Times.Once);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_3")]
        public async Task GetLogsAsync_LogsNameOrEmailFilters()
        {
            _repositoryMock.Setup(r => r.SearchAsync(It.IsAny<AuditLogQueryDTO>())).ReturnsAsync((new List<AuditLog>(), 0));

            await _sut.GetLogsAsync(new AuditLogQueryDTO { Patient = " Jansen ", User = "devries@test.nl", Search = " Appointment " });

            _repositoryMock.Verify(r => r.AddAsync(It.Is<AuditLog>(a =>
                a.Details!.Contains("patiënt 'Jansen'") && a.Details.Contains("gebruiker 'devries@test.nl'")
                && a.Details.Contains("zoekterm 'Appointment'"))), Times.Once);
        }

        [TestMethod]
        public async Task GetLogsAsync_SearchesWithMomentsInUtc()
        {
            var localFrom = new DateTime(2027, 1, 12, 9, 0, 0, DateTimeKind.Local);
            var unspecifiedTo = new DateTime(2027, 1, 13, 0, 0, 0, DateTimeKind.Unspecified);

            await _sut.GetLogsAsync(new AuditLogQueryDTO { From = localFrom, To = unspecifiedTo });

            _repositoryMock.Verify(r => r.SearchAsync(It.Is<AuditLogQueryDTO>(q =>
                q.From == localFrom.ToUniversalTime() && q.From!.Value.Kind == DateTimeKind.Utc
                && q.To == unspecifiedTo && q.To!.Value.Kind == DateTimeKind.Utc)), Times.Once);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_4")]
        public void AuditLogsController_IsOnlyForSystemAdministrator()
        {
            var attributes = typeof(AuditLogsController)
                .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
                .Cast<AuthorizeAttribute>()
                .ToList();

            Assert.AreEqual(1, attributes.Count);
            Assert.AreEqual(nameof(UserRole.Systeembeheerder), attributes[0].Roles);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_2")]
        public void AuditLogsController_HasNoEndpointToChangeOrDelete()
        {
            var writeVerbs = typeof(AuditLogsController).GetMethods()
                .SelectMany(m => m.GetCustomAttributes(typeof(Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute), true))
                .Cast<Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute>()
                .SelectMany(a => a.HttpMethods)
                .Where(v => v != "GET");

            Assert.AreEqual(0, writeVerbs.Count());
        }
    }
}
