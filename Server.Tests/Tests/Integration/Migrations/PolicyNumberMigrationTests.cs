using Microsoft.AspNetCore.DataProtection;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Server.Data;
using Server.Models.Enums;
using Server.Services;
using Server.Services.Interfaces;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration.Migrations;

[TestClass]
[TestCategory("Migration")]
public class PolicyNumberMigrationTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    private sealed record EncryptionContext(ServiceProvider Provider, IEncryptionService Service) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Provider.DisposeAsync();
    }

    private static EncryptionContext CreateEncryptionContext(string connectionString)
    {
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));
        services.AddDataProtection()
            .SetApplicationName("Medisharp")
            .PersistKeysToDbContext<AppDbContext>();
        services.AddScoped<IEncryptionService, EncryptionService>();

        var provider = services.BuildServiceProvider();
        var service = provider.GetRequiredService<IEncryptionService>();
        return new EncryptionContext(provider, service);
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
            // 1. Start vóór de encryptie- en kolomwijziging
            await db.GetService<IMigrator>().MigrateAsync("20261208151125_AddRejectionReasonEnum");

            // The user is written with SQL: the current model has columns this older schema does not have yet.
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO Users (FirstName, LastName, Email, PasswordHash, Role, FailedLoginAttempts)
                VALUES (N'Sanne', N'Bakker', N'sanne@example.test', N'x', N'Patient', 0);
                """);
            var userId = await db.Database.SqlQueryRaw<int>(
                "SELECT Id AS [Value] FROM Users WHERE Email = N'sanne@example.test'").SingleAsync();

            const string originalPolicyNumber = "POL-987654321";
            var nowUtc = DateTime.UtcNow;

            // 2. Schrijf oude waarden terwijl PolicyNumber en policy_number nog bestaan
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Patients (UserId, Bsn, PhoneNumber, Address, City, PolicyNumber)
                VALUES ({userId}, {"222333444"}, {"0611223344"}, {"Dorpsstraat 12"}, {"Leerdam"}, {originalPolicyNumber});

                DECLARE @PatientId int = CONVERT(int, SCOPE_IDENTITY());

                INSERT INTO claims (patient_id, policy_number, status, created_at, last_modified_at)
                VALUES (@PatientId, {originalPolicyNumber}, {"ToReview"}, {nowUtc}, {nowUtc});
                """);

            // 3. Migreer naar de stap waarin EncryptedPolicyNumber is toegevoegd (nog vóór DropColumn op PolicyNumber)
            await db.GetService<IMigrator>().MigrateAsync("20261208193002_AddEncryptionPolicyNumbers");

            // 4. Voer de backfill uit terwijl de oude kolom nog bestaat
            await using var encryption = CreateEncryptionContext(connection.ConnectionString);
            await MigrationHelper.BackfillPatientsFromLegacyColumnAsync(
                db,
                encryption.Service,
                MigrationHelper.PatientPolicyNumberPurpose);

            // 5. Migreer daarna door naar de laatste migratie (die oude kolommen dropt)
            await db.Database.MigrateAsync();

            // 6. Verifieer in een verse DbContext
            await using var verifyDb = new AppDbContext(options);
            var patient = await verifyDb.Patients.AsNoTracking().SingleAsync(p => p.UserId == userId);

            Assert.IsTrue(patient.HasInsurance);
            Assert.IsFalse(string.IsNullOrWhiteSpace(patient.EncryptedPolicyNumber));
            Assert.AreEqual(
                originalPolicyNumber,
                encryption.Service.Decrypt(
                    patient.EncryptedPolicyNumber!,
                    MigrationHelper.PatientPolicyNumberPurpose));
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}