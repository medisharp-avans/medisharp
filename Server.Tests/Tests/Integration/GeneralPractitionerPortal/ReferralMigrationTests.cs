using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Server.Data;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration.GeneralPractitionerPortal;

[TestClass]
[TestCategory("Integration")]
public class ReferralMigrationTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    [TestMethod]
    public async Task ExistingPatientAndReferralSurviveTheSharedMigration()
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
            var treatment = new TreatmentCode
            {
                Code = "ABC123", Description = "Fictief consult", Specialism = Specialism.Cardiologie,
                Cost = 1, DurationInQuarters = 2
            };
            db.Add(treatment);
            await db.SaveChangesAsync();

            // Users and GPs are written with SQL: the current model has columns this older schema does not have yet.
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO Users (FirstName, LastName, Email, PasswordHash, Role, FailedLoginAttempts)
                VALUES (N'Jan', N'Jansen', N'jan@example.test', N'x', N'Patient', 0),
                       (N'Dr.', N'Visser', N'gp@example.test', N'x', N'Huisarts', 0);
                INSERT INTO GeneralPractitioners (UserId)
                SELECT Id FROM Users WHERE Email = N'gp@example.test';
                """);
            var userId = await db.Database.SqlQueryRaw<int>(
                "SELECT Id AS [Value] FROM Users WHERE Email = N'jan@example.test'").SingleAsync();
            var gpId = await db.Database.SqlQueryRaw<int>(
                "SELECT Id AS [Value] FROM GeneralPractitioners").SingleAsync();

            // Write a row in the previous schema before the referral intake columns exist.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Patients (UserId, Bsn, PhoneNumber, Address, City, GeneralPractitionerId)
                VALUES ({userId}, {"111222333"}, {"0612345678"}, {"Teststraat 1"}, {"Utrecht"}, {gpId});
                INSERT INTO Referrals (PatientId, GeneralPractitionerId, Specialism, Reason, Questionnaire, TreatmentCode)
                VALUES (CONVERT(int, SCOPE_IDENTITY()), {gpId}, {"Cardiologie"}, {"Fictieve reden"}, {""}, {treatment.Code});
                """);
            // Fill the columns that the last migration converts or replaces.
            await db.GetService<IMigrator>().MigrateAsync("20261218154148_AddMissingEerModels");
            await db.Database.ExecuteSqlRawAsync("""
                UPDATE Patients SET PostalCode = N'1234 ab';
                UPDATE Referrals SET Allergies = N'Pinda', Questionnaire = N'Sinds een week?';
                INSERT INTO Specialists (UserId, Specialism)
                SELECT Id, N'Cardiologie' FROM Users WHERE Email = N'gp@example.test';
                INSERT INTO Appointments (PatientId, SpecialistId, ReferralId, StartTime, EndTime, Status)
                SELECT 1, SCOPE_IDENTITY(), 1, '2026-11-02T09:00:00', '2026-11-02T09:30:00', N'TeLaatGeannuleerd';
                INSERT INTO Attachments (Id, ReferralId, FileName, ContentType, StorageKey, SizeInBytes)
                VALUES (NEWID(), 1, N'a.pdf', N'application/pdf', N'x/y', 1);
                """);
            await db.Database.MigrateAsync();

            var appointment = await db.Appointments.SingleAsync();
            Assert.AreEqual("ABC123", appointment.TreatmentCode);
            Assert.AreEqual("Consult", appointment.Type);
            Assert.IsTrue(appointment.IsLateCancellation);
            var gpUserId = await db.GeneralPractitioners.Select(g => g.UserId).SingleAsync();
            Assert.AreEqual(gpUserId, (await db.Attachments.SingleAsync()).UploadedById);
            var allergy = await db.Allergies.SingleAsync();
            Assert.AreEqual(Allergen.Pinda, allergy.Description);
            Assert.AreEqual(gpUserId, allergy.AddedById);
            var referral = await db.Referrals.Include(r => r.Patient).SingleAsync(r => r.Id == 1);
            Assert.AreEqual(1, referral.PatientId);
            Assert.AreEqual("111222333", referral.Patient.Bsn);
            Assert.AreEqual("1234AB", referral.Patient.PostalCode);
            Assert.AreEqual("Sinds een week?", referral.ClinicalQuestion);
            Assert.AreEqual("ABC123", referral.TreatmentCode);
            Assert.AreEqual("Open", referral.Status);
            Assert.IsTrue(await db.TreatmentCodes.AnyAsync(code => code.Code == "Z0005"));
            Assert.IsFalse(db.Database.HasPendingModelChanges());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
