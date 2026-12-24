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
                       (N'Dr.', N'Visser', N'gp@example.test', N'x', N'Huisarts', 0),
                       (N'Anna', N'Bakker', N'anna@example.test', N'x', N'Patient', 0);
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
            await db.GetService<IMigrator>().MigrateAsync("20261216135119_AddAppointmentTreatmentCode");
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO Patients (UserId, Bsn, Address, City, IsTemporaryPatient, Email, PolicyNumber)
                SELECT Id, N'111222334', N'Teststraat 2', N'Utrecht', 0, N'contact@example.test', N'PolisNummer-001'
                FROM Users WHERE Email = N'anna@example.test';
                INSERT INTO Patients (UserId, Bsn, Address, City, IsTemporaryPatient, Email, PolicyNumber)
                VALUES (NULL, N'111222335', N'Teststraat 3', N'Utrecht', 1, NULL, N'PolisNummer-001');
                """);

            // Fill the columns that the last migration converts or replaces.
            await db.GetService<IMigrator>().MigrateAsync("20261218154148_AddMissingEerModels");
            await db.Database.ExecuteSqlRawAsync("""
                UPDATE Patients SET PostalCode = N'1234 ab';
                UPDATE Referrals SET Allergies = N'Pinda', Questionnaire = N'Sinds een week?';
                INSERT INTO Specialists (UserId, Specialism)
                SELECT Id, N'Cardiologie' FROM Users WHERE Email = N'gp@example.test';
                DECLARE @specialistId int = CONVERT(int, SCOPE_IDENTITY());
                INSERT INTO Appointments (PatientId, SpecialistId, ReferralId, StartTime, EndTime, Status)
                VALUES (1, @specialistId, 1, '2026-11-02T09:00:00', '2026-11-02T09:30:00', N'TeLaatGeannuleerd'),
                       (1, @specialistId, NULL, '2026-11-03T09:00:00', '2026-11-03T09:30:00', N'Ingepland');
                INSERT INTO Attachments (Id, ReferralId, FileName, ContentType, StorageKey, SizeInBytes)
                VALUES (NEWID(), 1, N'a.pdf', N'application/pdf', N'x/y', 1);
                """);
            await db.Database.MigrateAsync();

            var appointment = await db.Appointments.SingleAsync(a => a.ReferralId != null);
            var withoutReferral = await db.Appointments.SingleAsync(a => a.ReferralId == null);
            Assert.AreNotEqual(string.Empty, withoutReferral.TreatmentCode);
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
            Assert.AreEqual(ReferralStatus.Open, referral.Status);
            Assert.AreEqual("jan@example.test", referral.Patient.Email);
            var otherPatient = await db.Patients.AsNoTracking().SingleAsync(p => p.Bsn == "111222334");
            Assert.AreEqual("contact@example.test", otherPatient.Email);
            var temporaryPatient = await db.Patients.AsNoTracking().SingleAsync(p => p.Bsn == "111222335");
            Assert.IsTrue(temporaryPatient.IsTemporaryPatient);
            Assert.IsNull(temporaryPatient.Email);
            var constraintViolation = await Assert.ThrowsExactlyAsync<SqlException>(() =>
                db.Database.ExecuteSqlInterpolatedAsync($"UPDATE Patients SET Email = N' ' WHERE Id = {otherPatient.Id}"));
            Assert.AreEqual(547, constraintViolation.Number);
            Assert.IsTrue(await db.TreatmentCodes.AnyAsync(code => code.Code == "Z0005"));
            Assert.IsFalse(db.Database.HasPendingModelChanges());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}
