using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Server.Data;
using Server.Data.Configurations.Users;

#nullable disable

namespace Server.Migrations
{
    /// <summary>
    /// AC-BEH-04_2 and AC-BEH-04_3: an account can never be deleted, not by the patient, not by the administrator,
    /// and not with SQL outside the application. Deactivating (setting DeactivatedAt, added by AlignModelsWithEer)
    /// keeps the account and all data, as the law requires.
    /// </summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261224120000_AddUserPreventDeleteTrigger")]
    public partial class AddUserPreventDeleteTrigger : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // INSTEAD OF runs in place of the statement, so no row is touched.
            // TRUNCATE skips triggers, but SQL Server refuses TRUNCATE on Users because other tables refer to it.
            // CREATE OR ALTER: databases that ran the earlier AddUserDeactivation migration already have the trigger.
            migrationBuilder.Sql($@"
                CREATE OR ALTER TRIGGER [dbo].[{UserConfiguration.PreventDeleteTrigger}] ON [dbo].[Users]
                    INSTEAD OF DELETE
                AS
                BEGIN
                SET NOCOUNT ON;
                IF EXISTS (SELECT 1 FROM deleted)
                    THROW 51001, N'Accounts kunnen niet worden verwijderd. Deactiveer het account, zodat de gegevens bewaard blijven.', 1;
                END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"DROP TRIGGER IF EXISTS [dbo].[{UserConfiguration.PreventDeleteTrigger}];");
        }
    }
}
