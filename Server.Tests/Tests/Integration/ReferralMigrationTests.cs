using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Server.Data;
using Server.Exceptions;
using Server.Models;
using Server.Models.Enums;
using Server.Repositories;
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
            await db.GetService<IMigrator>().MigrateAsync("20261204103714_AddComputedFullNameProperty");
            var user = TestDbInitializer.CreateUser("Jan", "Jansen", "jan@example.test", UserRole.Patient);
            var gp = new GeneralPractitioner
            {
                User = TestDbInitializer.CreateUser("Dr.", "Visser", "gp@example.test", UserRole.Huisarts)
            };
            var treatment = new TreatmentCode
            {
                Code = "ABC123", Description = "Fictief consult", Specialism = Specialism.Cardiologie,
                Cost = 1, DurationInQuarters = 2
            };
            db.AddRange(user, gp, treatment);
            await db.SaveChangesAsync();

            // Write a row in the previous schema before the referral intake columns exist.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Patients (UserId, Bsn, PhoneNumber, Address, City, GeneralPractitionerId)
                VALUES ({user.Id}, {"111222333"}, {"0612345678"}, {"Teststraat 1"}, {"Utrecht"}, {gp.Id});
                INSERT INTO Referrals (PatientId, GeneralPractitionerId, Specialism, Reason, Questionnaire, TreatmentCode)
                VALUES (CONVERT(int, SCOPE_IDENTITY()), {gp.Id}, {"Cardiologie"}, {"Fictieve reden"}, {""}, {treatment.Code});
                """);
            await db.Database.MigrateAsync();
            var referral = await db.Referrals.Include(r => r.Patient).SingleAsync(r => r.Id == 1);
            Assert.AreEqual(1, referral.PatientId);
            Assert.AreEqual("111222333", referral.Patient.Bsn);
            Assert.AreEqual("ABC123", referral.TreatmentCode);
            Assert.AreEqual("Open", referral.Status);
            Assert.IsTrue(await db.TreatmentCodes.AnyAsync(code => code.Code == "Z0005"));
            Assert.IsTrue(await db.ReferralOptions.AnyAsync(option => option.Name == "Pinda"));
            Assert.IsFalse(db.Database.HasPendingModelChanges());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ConcurrentRegistrationReusesThePatientOnlyIfDetailsMatch(bool matching)
    {
        var registered = new Patient { Bsn = ReferralTestData.Bsn, FirstName = "Sam",
            LastName = matching ? "Dalen" : "AndereTestnaam", PostalCode = "1234 AB" };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(TestSettings.ConnectionString)
            .AddInterceptors(new RegisterPatientBeforeSave(registered)).Options;
        await using var concurrent = new AppDbContext(options);
        var repo = new ReferralRepository(concurrent);
        var submitted = new Patient { Bsn = ReferralTestData.Bsn, FirstName = "Sam", LastName = "Dalen",
            PostalCode = "1234 AB" };
        var referral = new Referral { GeneralPractitionerId = 1, Specialism = Specialism.KNO,
            Reason = "Fictieve reden", TreatmentCode = "Z0005" };

        if (matching)
        {
            await repo.AddIntakeAsync(submitted, referral, CancellationToken.None);
            Assert.AreEqual(registered.Id, (await DbContext.Referrals.SingleAsync(r => r.Id == referral.Id)).PatientId);
        }
        else
        {
            await Assert.ThrowsAsync<PatientDetailsMismatchException>(() =>
                repo.AddIntakeAsync(submitted, referral, CancellationToken.None));
            Assert.IsFalse(await DbContext.Referrals.AnyAsync(r => r.PatientId == registered.Id));
        }
        Assert.AreEqual(registered.Id, (await DbContext.Patients.SingleAsync(p => p.Bsn == submitted.Bsn)).Id);
    }

    private class RegisterPatientBeforeSave(Patient patient) : SaveChangesInterceptor
    {
        private bool _registered;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (_registered) return result;
            _registered = true;
            await using var other = TestDatabase.CreateDbContext();
            other.Patients.Add(patient);
            await other.SaveChangesAsync(cancellationToken);
            return result;
        }
    }
}
