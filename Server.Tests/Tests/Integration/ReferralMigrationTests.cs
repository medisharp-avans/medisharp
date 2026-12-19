using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Server.Data;
using Server.Models;
using Server.Models.Enums;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration;

[TestClass]
[TestCategory("Integration")]
public class ReferralMigrationTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    [TestMethod]
    public async Task ExistingPatientReferralAndAppointmentsSurviveMigrations()
    {
        var connection = new SqlConnectionStringBuilder(TestSettings.ConnectionString)
        {
            InitialCatalog = $"MediSharpUpgrade_{Guid.NewGuid():N}Test"
        };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection.ConnectionString).Options;
        await using var db = new AppDbContext(options);
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261204113332_AddAccountLockoutAndPasswordReset");
            // The users are written with SQL in the schema of that moment: the current User model has
            // columns that later migrations add (such as DeactivatedAt, BEH-04), so EF cannot insert them yet.
            var userId = await InsertUserAsync(db, "Jan", "Jansen", "jan@example.test", UserRole.Patient);
            var otherUserId = await InsertUserAsync(db, "Anna", "Bakker", "anna@example.test", UserRole.Patient);
            var gpUserId = await InsertUserAsync(db, "Dr.", "Visser", "gp@example.test", UserRole.Huisarts);
            var gpId = (await db.Database.SqlQuery<int>($"""
                INSERT INTO GeneralPractitioners (UserId) OUTPUT INSERTED.Id AS Value VALUES ({gpUserId})
                """).ToListAsync()).Single();
            var treatment = new TreatmentCode
            {
                Code = "ABC123", Description = "Fictief consult", Specialism = Specialism.Cardiologie,
                Cost = 1, DurationInQuarters = 2
            };
            var specialistUserId = await InsertUserAsync(db, "Dr.", "Bakker", "specialist@example.test", UserRole.Specialist);
            var specialistId = (await db.Database.SqlQuery<int>($"""
                INSERT INTO Specialists (UserId, Specialism) OUTPUT INSERTED.Id AS Value
                VALUES ({specialistUserId}, {(int)Specialism.Cardiologie})
                """).ToListAsync()).Single();
            db.Add(treatment);
            await db.SaveChangesAsync();

            // Write a row in the previous schema before the referral intake columns exist.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Patients (UserId, Bsn, PhoneNumber, Address, City, GeneralPractitionerId)
                VALUES ({userId}, {"111222333"}, {"0612345678"}, {"Teststraat 1"}, {"Utrecht"}, {gpId});
                DECLARE @patientId int = CONVERT(int, SCOPE_IDENTITY());
                INSERT INTO Referrals (PatientId, GeneralPractitionerId, Specialism, Reason, Questionnaire, TreatmentCode)
                VALUES (@patientId, {gpId}, {"Cardiologie"}, {"Fictieve reden"}, {""}, {treatment.Code});
                DECLARE @referralId int = CONVERT(int, SCOPE_IDENTITY());
                INSERT INTO Appointments (PatientId, SpecialistId, ReferralId, StartTime, EndTime, Status)
                VALUES (@patientId, {specialistId}, @referralId, '2026-12-01T10:00:00', '2026-12-01T10:30:00', 'Ingepland'),
                       (@patientId, {specialistId}, NULL, '2026-12-02T10:00:00', '2026-12-02T10:30:00', 'Ingepland');
                """);

            await db.GetService<IMigrator>().MigrateAsync("20261216135119_AddAppointmentTreatmentCode");
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Patients (UserId, Bsn, Address, City, IsTemporaryPatient, Email)
                VALUES ({otherUserId}, '111222334', N'Teststraat 2', N'Utrecht', 0, N'contact@example.test'),
                       (NULL, '111222335', N'Teststraat 3', N'Utrecht', 1, NULL);
                """);

            await db.Database.MigrateAsync();
            var referral = await db.Referrals.Include(r => r.Patient).SingleAsync(r => r.Id == 1);
            Assert.AreEqual(1, referral.PatientId);
            Assert.AreEqual("111222333", referral.Patient.Bsn);
            Assert.AreEqual("jan@example.test", referral.Patient.Email);
            var otherPatient = await db.Patients.AsNoTracking().SingleAsync(p => p.Bsn == "111222334");
            Assert.AreEqual("contact@example.test", otherPatient.Email);
            var temporaryPatient = await db.Patients.AsNoTracking().SingleAsync(p => p.Bsn == "111222335");
            Assert.IsTrue(temporaryPatient.IsTemporaryPatient);
            Assert.IsNull(temporaryPatient.Email);
            var constraintViolation = await Assert.ThrowsExactlyAsync<SqlException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync($"UPDATE Patients SET Email = N' ' WHERE Id = {otherPatient.Id}"));
            Assert.AreEqual(547, constraintViolation.Number);
            Assert.AreEqual("ABC123", referral.TreatmentCode);
            Assert.AreEqual(ReferralStatus.Open, referral.Status);
            var appointments = await db.Appointments.AsNoTracking().ToListAsync();
            Assert.HasCount(2, appointments);
            Assert.AreEqual(treatment.Code, appointments.Single(a => a.ReferralId == referral.Id).TreatmentCode);
            Assert.IsNull(appointments.Single(a => a.ReferralId is null).TreatmentCode);
            Assert.IsTrue(await db.TreatmentCodes.AnyAsync(code => code.Code == "Z0005"));
            Assert.IsTrue(await db.ReferralOptions.AnyAsync(option => option.Name == "Pinda"));
            Assert.IsFalse(db.Database.HasPendingModelChanges());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    /// <summary>Inserts a user with only the columns that existed at AddAccountLockoutAndPasswordReset.</summary>
    private static async Task<int> InsertUserAsync(AppDbContext db, string firstName, string lastName, string email, UserRole role)
    {
        var passwordHash = TestDbInitializer.CreateUser(firstName, lastName, email, role).PasswordHash;
        var ids = await db.Database.SqlQuery<int>($"""
            INSERT INTO Users (FirstName, LastName, Email, PasswordHash, Role, IsActive, IsLockedOut, FailedLoginAttempts)
            OUTPUT INSERTED.Id AS Value
            VALUES ({firstName}, {lastName}, {email}, {passwordHash}, {role.ToString()}, 1, 0, 0)
            """).ToListAsync();
        return ids.Single();
    }
}
