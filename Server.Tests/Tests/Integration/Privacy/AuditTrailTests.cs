using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Data.Interceptors;
using Server.Repositories;
using Server.Services;
using Server.Services.Interfaces;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration.Privacy
{
    /// <summary>
    /// Integration tests of the audit trail (PRI-02) on the real test database: the interceptor logs
    /// adds, changes and deletes, the trigger refuses changes to lines, and viewing the trail is logged.
    /// </summary>
    [TestClass]
    public class AuditTrailTests : DatabaseTestBase
    {
        private static readonly DateTime Start = new(2027, 3, 10, 9, 0, 0, DateTimeKind.Utc);

        /// <summary>The logged in user the interceptor and service see; <c>null</c> means nobody is logged in.</summary>
        private sealed class FakeCurrentUser : ICurrentUserService
        {
            public CurrentUser? User { get; set; }
            public CurrentUser? Get() => User;
        }

        private FakeCurrentUser _currentUser = null!;
        private AppDbContext _auditedContext = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

        [TestInitialize]
        public void CreateAuditedContext()
        {
            _currentUser = new FakeCurrentUser { User = new CurrentUser(3, "devries@test.nl", UserRole.Specialist) };
            _auditedContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(TestSettings.ConnectionString)
                .AddInterceptors(new AuditSaveChangesInterceptor(_currentUser, TimeProvider.System))
                .Options);
        }

        [TestCleanup]
        public async Task DisposeAuditedContextAsync() => await _auditedContext.DisposeAsync();

        private async Task<Appointment> AddAppointmentAsync()
        {
            var patient = await _auditedContext.Patients.OrderBy(p => p.Id).FirstAsync();
            var specialist = await _auditedContext.Specialists.OrderBy(s => s.Id).FirstAsync();
            var appointment = new Appointment
            {
                PatientId = patient.Id,
                SpecialistId = specialist.Id,
                StartTime = Start,
                EndTime = Start.AddHours(1),
                Status = AppointmentStatus.Ingepland,
                TreatmentCode = "ABC123",
            };
            _auditedContext.Appointments.Add(appointment);
            await _auditedContext.SaveChangesAsync();
            return appointment;
        }

        private Task<List<AuditLog>> LinesAsync() =>
            DbContext.AuditLogs.AsNoTracking().OrderBy(a => a.Id).ToListAsync();

        [TestMethod]
        [TestCategory("AC-PRI-02_1")]
        public async Task Add_RecordsWhoWithWhichRoleWhatPatientAndWhen()
        {
            var before = DateTime.UtcNow.AddSeconds(-5);

            var appointment = await AddAppointmentAsync();

            var line = (await LinesAsync()).Single();
            Assert.AreEqual(3, line.UserId);
            Assert.AreEqual("devries@test.nl", line.UserEmail);
            Assert.AreEqual(UserRole.Specialist, line.UserRole);
            Assert.AreEqual(AuditAction.Toevoegen, line.Action);
            Assert.AreEqual(nameof(Appointment), line.EntityType);
            Assert.AreEqual(appointment.Id.ToString(), line.EntityId);
            Assert.AreEqual(appointment.PatientId, line.PatientId);
            Assert.IsTrue(line.Timestamp >= before && line.Timestamp <= DateTime.UtcNow.AddSeconds(5));
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_1")]
        public async Task Change_RecordsChangedFieldNamesButNotTheValues()
        {
            var appointment = await AddAppointmentAsync();

            appointment.Status = AppointmentStatus.Geannuleerd;
            await _auditedContext.SaveChangesAsync();

            var line = (await LinesAsync()).Last();
            Assert.AreEqual(AuditAction.Wijzigen, line.Action);
            Assert.AreEqual(appointment.Id.ToString(), line.EntityId);
            Assert.AreEqual(appointment.PatientId, line.PatientId);
            Assert.AreEqual("Gewijzigde velden: Status", line.Details);
            Assert.IsFalse(line.Details!.Contains(nameof(AppointmentStatus.Geannuleerd)));
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_1")]
        public async Task Delete_RecordsDeletedRecordAndPatient()
        {
            var appointment = await AddAppointmentAsync();

            _auditedContext.Appointments.Remove(appointment);
            await _auditedContext.SaveChangesAsync();

            var line = (await LinesAsync()).Last();
            Assert.AreEqual(AuditAction.Verwijderen, line.Action);
            Assert.AreEqual(appointment.Id.ToString(), line.EntityId);
            Assert.AreEqual(appointment.PatientId, line.PatientId);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_1")]
        public async Task FailedSave_LeavesNoAuditLine()
        {
            _auditedContext.Appointments.Add(new Appointment
            {
                PatientId = 999_999, // does not exist: the foreign key fails
                SpecialistId = 1,
                StartTime = Start,
                EndTime = Start.AddHours(1),
                Status = AppointmentStatus.Ingepland,
                TreatmentCode = "ABC123",
            });

            await Assert.ThrowsExactlyAsync<DbUpdateException>(() => _auditedContext.SaveChangesAsync());

            Assert.AreEqual(0, (await LinesAsync()).Count);
        }

        [TestMethod]
        public async Task SaveWithoutLoggedInUser_IsNotLogged()
        {
            _currentUser.User = null;

            await AddAppointmentAsync();

            Assert.AreEqual(0, (await LinesAsync()).Count);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_2")]
        public async Task ChangingOrDeletingAuditLineThroughApplication_IsRefused()
        {
            await AddAppointmentAsync();
            var line = await _auditedContext.AuditLogs.SingleAsync();

            line.Details = "aangepast";
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _auditedContext.SaveChangesAsync());

            _auditedContext.ChangeTracker.Clear();
            _auditedContext.AuditLogs.Remove(line);
            await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => _auditedContext.SaveChangesAsync());

            Assert.IsNull((await LinesAsync()).Single().Details);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_2")]
        public async Task ChangingOrDeletingAuditLineInDatabase_IsRefusedByTrigger()
        {
            await AddAppointmentAsync();

            await Assert.ThrowsExactlyAsync<SqlException>(() =>
                TestDatabase.ExecuteAsync("UPDATE AuditLogs SET UserEmail = @email", new SqlParameter("@email", "iemand@test.nl")));
            await Assert.ThrowsExactlyAsync<SqlException>(() => TestDatabase.ExecuteAsync("DELETE FROM AuditLogs"));

            var line = (await LinesAsync()).Single();
            Assert.AreEqual("devries@test.nl", line.UserEmail);
        }

        [TestMethod]
        [TestCategory("AC-PRI-02_3")]
        public async Task ViewingAuditTrail_IsLoggedWithAdministratorAndMoment()
        {
            var appointment = await AddAppointmentAsync();
            _currentUser.User = new CurrentUser(10, "beheerder1@test.nl", UserRole.Systeembeheerder);
            var service = new AuditService(new AuditLogRepository(_auditedContext), _currentUser, TimeProvider.System);

            var page = await service.GetLogsAsync(new AuditLogQueryDTO { PatientId = appointment.PatientId });

            var view = (await LinesAsync()).Last();
            Assert.AreEqual(10, view.UserId);
            Assert.AreEqual(UserRole.Systeembeheerder, view.UserRole);
            Assert.AreEqual(AuditAction.Inzien, view.Action);
            Assert.AreEqual(nameof(AuditLog), view.EntityType);
            Assert.AreEqual(appointment.PatientId, view.PatientId);

            // The view is logged before searching, so the administrator sees it in the result too
            Assert.AreEqual(2, page.TotalCount);
            Assert.AreEqual(view.Id, page.Items[0].Id);
        }

        [TestMethod]
        public async Task Search_FiltersAndPagesNewestFirst()
        {
            var appointment = await AddAppointmentAsync();
            appointment.Status = AppointmentStatus.Geannuleerd;
            await _auditedContext.SaveChangesAsync();
            var repository = new AuditLogRepository(DbContext);

            var (changes, changesCount) = await repository.SearchAsync(new AuditLogQueryDTO { Action = AuditAction.Wijzigen });
            var (firstPage, totalCount) = await repository.SearchAsync(new AuditLogQueryDTO { PageSize = 1 });
            var (otherPatient, otherCount) = await repository.SearchAsync(new AuditLogQueryDTO { PatientId = 999_999 });

            Assert.AreEqual(1, changesCount);
            Assert.AreEqual(AuditAction.Wijzigen, changes.Single().Action);
            Assert.AreEqual(2, totalCount);
            Assert.AreEqual(AuditAction.Wijzigen, firstPage.Single().Action);
            Assert.AreEqual(0, otherCount);
            Assert.AreEqual(0, otherPatient.Count);
        }

        [TestMethod]
        public async Task Search_FindsPatientAndUserByNameOrEmail()
        {
            var appointment = await AddAppointmentAsync();
            var patientUser = await DbContext.Patients.Where(p => p.Id == appointment.PatientId).Select(p => p.User!).SingleAsync();
            var repository = new AuditLogRepository(DbContext);

            var (byPatientName, _) = await repository.SearchAsync(new AuditLogQueryDTO { Patient = $" {patientUser.FirstName} {patientUser.LastName} " });
            var (byPatientEmail, _) = await repository.SearchAsync(new AuditLogQueryDTO { Patient = patientUser.Email.ToUpperInvariant() });
            var (byUserEmail, _) = await repository.SearchAsync(new AuditLogQueryDTO { User = "devries@" });
            var (byUnknownUser, _) = await repository.SearchAsync(new AuditLogQueryDTO { User = "niemand-bekend" });
            var (byUnknownPatient, _) = await repository.SearchAsync(new AuditLogQueryDTO { Patient = "niemand-bekend" });

            Assert.AreEqual(appointment.PatientId, byPatientName.Single().PatientId);
            Assert.AreEqual(appointment.PatientId, byPatientEmail.Single().PatientId);
            Assert.AreEqual("devries@test.nl", byUserEmail.Single().UserEmail);
            Assert.AreEqual(0, byUnknownUser.Count);
            Assert.AreEqual(0, byUnknownPatient.Count);
        }

        [TestMethod]
        public async Task Search_FreeText_FindsUserKindOfDataAndDetails()
        {
            await AddAppointmentAsync();
            var repository = new AuditLogRepository(DbContext);

            var (byUser, _) = await repository.SearchAsync(new AuditLogQueryDTO { Search = " DEVRIES@ " });
            var (byEntity, _) = await repository.SearchAsync(new AuditLogQueryDTO { Search = "Appointment" });
            var (byUnknown, _) = await repository.SearchAsync(new AuditLogQueryDTO { Search = "niemand-bekend" });

            Assert.AreEqual("devries@test.nl", byUser.Single().UserEmail);
            Assert.AreEqual("Appointment", byEntity.Single().EntityType);
            Assert.AreEqual(0, byUnknown.Count);
        }

        [TestMethod]
        public async Task Search_SortsOnTheChosenColumnAndDefaultsToNewestFirst()
        {
            var appointment = await AddAppointmentAsync();
            appointment.Status = AppointmentStatus.Geannuleerd;
            await _auditedContext.SaveChangesAsync();
            var repository = new AuditLogRepository(DbContext);

            var (newestFirst, _) = await repository.SearchAsync(new AuditLogQueryDTO());
            var (oldestFirst, _) = await repository.SearchAsync(new AuditLogQueryDTO { SortBy = "Timestamp" });
            var (byAction, _) = await repository.SearchAsync(new AuditLogQueryDTO { SortBy = "action" });
            var (byActionDescending, _) = await repository.SearchAsync(new AuditLogQueryDTO { SortBy = "Action", SortDescending = true });
            var (unknownColumn, _) = await repository.SearchAsync(new AuditLogQueryDTO { SortBy = "bestaat-niet" });

            Assert.IsGreaterThanOrEqualTo(newestFirst[1].Timestamp, newestFirst[0].Timestamp);
            CollectionAssert.AreEqual(newestFirst.Select(l => l.Id).ToList(), unknownColumn.Select(l => l.Id).ToList());
            Assert.IsLessThanOrEqualTo(oldestFirst[1].Timestamp, oldestFirst[0].Timestamp);
            Assert.AreEqual(AuditAction.Toevoegen, byAction[0].Action);
            Assert.AreEqual(AuditAction.Wijzigen, byActionDescending[0].Action);
        }
    }
}
