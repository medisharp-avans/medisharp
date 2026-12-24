using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Data.Configurations.Users;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration
{
    /// <summary>
    /// AC-BEH-04_2 and AC-BEH-04_3, "ook niet buiten de app om": the trigger on Users refuses every DELETE, also
    /// straight SQL on the database, so an account and the data that refers to it can never be removed.
    /// </summary>
    [TestClass]
    [TestCategory("Integration")]
    [TestCategory("BEH-04")]
    public class UserDeletionTriggerTests : DatabaseTestBase
    {
        protected override Func<DbContext, Task>? GetTestDataInitializer() => new BaseTestDataInitializer().SeedAsync;

        [TestMethod]
        [TestCategory("AC-BEH-04_3")]
        public async Task DeleteWithSql_IsRefusedAndTheAccountStays()
        {
            var before = await DbContext.Users.CountAsync();

            var error = await Assert.ThrowsAsync<SqlException>(() =>
                TestDatabase.ExecuteAsync("DELETE FROM dbo.Users WHERE Email = @email", new SqlParameter("@email", "beheerder1@test.nl")));

            StringAssert.Contains(error.Message, "Accounts kunnen niet worden verwijderd");
            Assert.AreEqual(before, await DbContext.Users.CountAsync());
        }

        [TestMethod]
        [TestCategory("AC-BEH-04_2")]
        public async Task DeletingAPatientAccountWithSql_IsRefused()
        {
            var error = await Assert.ThrowsAsync<SqlException>(() =>
                TestDatabase.ExecuteAsync("DELETE FROM dbo.Users WHERE Email = @email", new SqlParameter("@email", "jan.jansen@test.nl")));

            StringAssert.Contains(error.Message, "Deactiveer het account");
            Assert.IsTrue(await DbContext.Users.AnyAsync(u => u.Email == "jan.jansen@test.nl"));
        }

        [TestMethod]
        [TestCategory("AC-BEH-04_3")]
        public async Task DeleteAllUsers_IsRefusedForEveryRow()
        {
            var before = await DbContext.Users.CountAsync();

            await Assert.ThrowsAsync<SqlException>(() => TestDatabase.ExecuteAsync("DELETE FROM dbo.Users"));

            Assert.AreEqual(before, await DbContext.Users.CountAsync());
        }

        [TestMethod]
        [TestCategory("AC-BEH-04_3")]
        public async Task DeleteThroughEntityFramework_IsRefused()
        {
            var user = await DbContext.Users.SingleAsync(u => u.Email == "beheerder1@test.nl");
            DbContext.Users.Remove(user);

            await Assert.ThrowsAsync<DbUpdateException>(() => DbContext.SaveChangesAsync());

            await using var check = TestDatabase.CreateDbContext();
            Assert.IsTrue(await check.Users.AnyAsync(u => u.Email == "beheerder1@test.nl"));
        }

        [TestMethod]
        public async Task UpdatesStillWork_SoDeactivatingIsPossible()
        {
            var changed = await TestDatabase.ExecuteAsync(
                "UPDATE dbo.Users SET DeactivatedAt = SYSUTCDATETIME() WHERE Email = @email", new SqlParameter("@email", "jan.jansen@test.nl"));

            Assert.AreEqual(1, changed);
        }

        [TestMethod]
        public async Task TriggerExistsAndIsEnabled()
        {
            var rows = await TestDatabase.QueryAsync(
                "SELECT is_disabled FROM sys.triggers WHERE name = @name AND parent_id = OBJECT_ID('dbo.Users')",
                new SqlParameter("@name", UserConfiguration.PreventDeleteTrigger));

            Assert.AreEqual(1, rows.Rows.Count);
            Assert.IsFalse((bool)rows.Rows[0]["is_disabled"]);
        }
    }
}
