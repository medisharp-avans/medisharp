using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Server.Data;
using Server.Exceptions;
using Server.Models;
using Server.Models.Enums;
using Server.Repositories;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;
using Server.Tests.Utils;

namespace Server.Tests.Tests.Integration;

[TestClass]
[TestCategory("Integration")]
public class ReferralRepositoryTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ConcurrentRegistrationReusesThePatientOnlyIfDetailsMatch(bool matching)
    {
        var registered = new Patient { Bsn = AfsHelper.Bsn, FirstName = "Sam",
            LastName = matching ? "Dalen" : "AndereTestnaam", PostalCode = "1234 AB",
            IsTemporaryPatient = true };
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(TestSettings.ConnectionString)
            .AddInterceptors(new RegisterPatientBeforeSave(registered)).Options;
        await using var concurrent = new AppDbContext(options);
        var repo = new ReferralRepository(concurrent);
        var submitted = new Patient { Bsn = AfsHelper.Bsn, FirstName = "Sam", LastName = "Dalen",
            PostalCode = "1234 AB", IsTemporaryPatient = true };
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
