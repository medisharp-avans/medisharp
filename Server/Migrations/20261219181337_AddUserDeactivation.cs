using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Server.Data.Configurations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddUserDeactivation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DeactivatedAt",
                table: "Users",
                type: "datetime2",
                nullable: true);

            // AC-BEH-04_2 and AC-BEH-04_3: an account can never be deleted, not by the patient, not by the administrator,
            // and not with SQL outside the application. INSTEAD OF runs in place of the statement, so no row is touched.
            // Deactivating (IsActive = 0) keeps the account and all data, as the law requires.
            // TRUNCATE skips triggers, but SQL Server refuses TRUNCATE on Users because other tables refer to it.
            migrationBuilder.Sql($@"
                CREATE TRIGGER [dbo].[{UserConfiguration.PreventDeleteTrigger}] ON [dbo].[Users]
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

            migrationBuilder.DropColumn(
                name: "DeactivatedAt",
                table: "Users");
        }
    }
}
