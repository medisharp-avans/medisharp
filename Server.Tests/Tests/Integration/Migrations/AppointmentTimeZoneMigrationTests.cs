using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Server.Data;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.Utils;
using Server.Utils;

namespace Server.Tests.Tests.Integration.Migrations;

[TestClass]
[TestCategory("Migration")]
public class AppointmentTimeZoneMigrationTests : DatabaseTestBase
{
    protected override Func<DbContext, Task> GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

    [TestMethod]
    public async Task AppointmentAt0900DutchLocalStays0900InWinterAndSummerAfterUpgrade()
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

            var winterStartLocal = new DateTime(2026, 1, 15, 9, 0, 0, DateTimeKind.Unspecified);
            var summerStartLocal = new DateTime(2026, 7, 15, 9, 0, 0, DateTimeKind.Unspecified);

            // Simuleer bestaande rijen die op development als Nederlandse lokale tijd (09:00) stonden
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO Appointments (StartTime, EndTime)
                VALUES
                    ({winterStartLocal}, {winterStartLocal.AddMinutes(30)}),
                    ({summerStartLocal}, {summerStartLocal.AddMinutes(30)});
                """);

            await db.Database.MigrateAsync();
            await MigrationHelper.BackfillAppointmentsLocalToUtcAsync(db);

            await using var verifyDb = new AppDbContext(options);
            var appointments = await verifyDb.Appointments
                .AsNoTracking()
                .OrderBy(a => a.StartTime)
                .ToListAsync();

            Assert.AreEqual(2, appointments.Count);

            var winterAsDutch = ConvertDateTimeTo.DutchTime(appointments[0].StartTime);
            var summerAsDutch = ConvertDateTimeTo.DutchTime(appointments[1].StartTime);

            Assert.AreEqual(new TimeOnly(9, 0), TimeOnly.FromDateTime(winterAsDutch));
            Assert.AreEqual(new TimeOnly(9, 0), TimeOnly.FromDateTime(summerAsDutch));
            Assert.IsFalse(verifyDb.Database.HasPendingModelChanges());
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }
}