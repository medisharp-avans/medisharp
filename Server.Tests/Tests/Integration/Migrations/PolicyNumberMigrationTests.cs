using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Server.Data;
using Server.Models.Enums;
using Server.Services;
using Server.Services.InterFaces;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration.Migrations;

[TestClass]
[TestCategory("Migration")]
public class PolicyNumberMigrationTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    private static IEncryptionService CreateEncryptionService(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
        services.AddDataProtection()
            .SetApplicationName("Medisharp")
            .PersistKeysToDbContext<AppDbContext>();
        services.AddScoped<IEncryptionService, EncryptionService>();

        var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IEncryptionService>();
    }

    [TestMethod]
    public async Task ExistingInsuredPatientAndClaimKeepEncryptedPolicyNumberAfterUpgrade()
    {
        var connection = new SqlConnectionStringBuilder(TestSettings.ConnectionString)
        {
            InitialCatalog = $"MediSharpUpgrade_{Guid.NewGuid():N}Test"
        };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection.ConnectionString).Options;
        await using var db = new AppDbContext(options);

        try
        {
            // 1. Migreer naar het punt net vóór de encryptie-/kolomwijziging
            await db.GetService<IMigrator>().MigrateAsync("20261208151125_AddRejectionReasonEnum");

            var user = TestDbInitializer.CreateUser("Sanne", "Bakker", "sanne@example.test", UserRole.Patient);
            db.Add(user);
            await db.SaveChangesAsync();

            const string originalPolicyNumber = "POL-987654321";
            var nowUtc = DateTime.UtcNow;

            // 2. Schrijf in het oude schema vóórdat PolicyNumber / policy_number wordt verwijderd
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Patients (UserId, Bsn, PhoneNumber, Address, City, PolicyNumber)
                VALUES ({user.Id}, {"222333444"}, {"0611223344"}, {"Dorpsstraat 12"}, {"Leerdam"}, {originalPolicyNumber});

                DECLARE @PatientId int = CONVERT(int, SCOPE_IDENTITY());

                INSERT INTO claims (patient_id, policy_number, status, created_at, last_modified_at)
                VALUES (@PatientId, {originalPolicyNumber}, {"ToReview"}, {nowUtc}, {nowUtc});
                """);

            // 3. Migreer naar de encryptiemigratie (vóórdat oude kolommen verdwijnen) en voer backfill uit
            await db.GetService<IMigrator>().MigrateAsync("AddEncryptionPolicyNumbers");

            var encryptionService = CreateEncryptionService(connection.ConnectionString);
            await MigrationHelper.BackfillPatientsFromLegacyColumnAsync(
                db,
                encryptionService,
                MigrationHelper.PatientPolicyNumberPurpose);

            // Pas eventueel vervolgmigraties toe (zoals het droppen van oude kolommen):
            // await db.Database.MigrateAsync();

            // 4. Controleer met een verse context dat de patiënt verzekerd blijft en ontsleutelbaar is
            await using var verifyDb = new AppDbContext(options);
            var patient = await verifyDb.Patients.AsNoTracking().SingleAsync(p => p.UserId == user.Id);

            Assert.IsTrue(patient.HasInsurance);
            Assert.IsFalse(string.IsNullOrWhiteSpace(patient.EncryptedPolicyNumber));

            var decryptedPatientPolicy = encryptionService.Decrypt(
                patient.EncryptedPolicyNumber!,
                MigrationHelper.PatientPolicyNumberPurpose);
            Assert.AreEqual(originalPolicyNumber, decryptedPatientPolicy);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}