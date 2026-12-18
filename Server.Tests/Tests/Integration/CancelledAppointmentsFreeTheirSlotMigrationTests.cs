using Server.Utils;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Server.Migrations;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Tests.TestDb.QueryHelpers;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// Tests the rollback (Down) of the migration that lets a cancelled appointment free its time slot (AFS-04a).
    /// Only the Down commands of this migration are run, inside a transaction that is always rolled back,
    /// so the test database keeps its current schema for the other tests.
    /// </summary>
    [TestClass]
    public class CancelledAppointmentsFreeTheirSlotMigrationTests : DatabaseTestBase
    {
        private const string Jan = "Jan Jansen";
        private const string Piet = "Piet Pietersen";
        private const string DeVries = "Dr. De Vries";

        private static readonly DateTime Start = new(2027, 1, 12, 10, 0, 0);

        protected override Func<DbContext, Task>? GetTestDataInitializer() => Afs04TestDataInitializer.SeedAsync;

        /// <summary>Runs the Down commands of the migration in a transaction and always rolls it back.</summary>
        private async Task RunDownAndRollBackAsync()
        {
            var migration = new CancelledAppointmentsFreeTheirSlot { ActiveProvider = DbContext.Database.ProviderName! };
            var commands = DbContext.GetService<IMigrationsSqlGenerator>().Generate(migration.DownOperations);

            await using var transaction = await DbContext.Database.BeginTransactionAsync();
            try
            {
                foreach (var command in commands)
                    await DbContext.Database.ExecuteSqlRawAsync(command.CommandText);
            }
            finally
            {
                await transaction.RollbackAsync();
            }
        }

        private static async Task<int> AppointmentsInSlotAsync(DateTime start) =>
            Convert.ToInt32((await TestDatabase.QueryAsync(
                "SELECT COUNT(*) FROM Appointments WHERE StartTime = @start",
                new SqlParameter("@start", ConvertDateTimeTo.UtcTime(start)))).Rows[0][0]);

        [TestMethod]
        [TestCategory("TC-AFS-04a_1_1")]
        public async Task Down_CancelledSlotBookedAgain_IsRefusedWithAClearMessageAndKeepsBothAppointments()
        {
            var cancelled = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);
            await TestDatabase.ExecuteAsync("UPDATE Appointments SET Status = N'Geannuleerd' WHERE Id = @id",
                new SqlParameter("@id", cancelled));
            await AfsAppointmentsQueries.CreateAppointmentAsync(Piet, DeVries, Start);

            var ex = await Assert.ThrowsExactlyAsync<SqlException>(RunDownAndRollBackAsync);

            Assert.Contains("Rollback gestopt", ex.Message);
            Assert.AreEqual(2, await AppointmentsInSlotAsync(Start));
        }

        [TestMethod]
        public async Task Down_WithoutDoubleSlots_Succeeds()
        {
            var cancelled = await AfsAppointmentsQueries.CreateAppointmentAsync(Jan, DeVries, Start);
            await TestDatabase.ExecuteAsync("UPDATE Appointments SET Status = N'Geannuleerd' WHERE Id = @id",
                new SqlParameter("@id", cancelled));

            await RunDownAndRollBackAsync();

            Assert.AreEqual(1, await AppointmentsInSlotAsync(Start));
        }
    }
}
