using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Server.Data.Configurations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditLogs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditLogs",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Timestamp = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UserId = table.Column<int>(type: "int", nullable: false),
                    UserEmail = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UserRole = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EntityType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    EntityId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    PatientId = table.Column<int>(type: "int", nullable: true),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditLogs", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_PatientId_Timestamp",
                table: "AuditLogs",
                columns: new[] { "PatientId", "Timestamp" });

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_Timestamp",
                table: "AuditLogs",
                column: "Timestamp");

            migrationBuilder.CreateIndex(
                name: "IX_AuditLogs_UserId_Timestamp",
                table: "AuditLogs",
                columns: new[] { "UserId", "Timestamp" });

            // AC-PRI-02_2: nobody can change or delete a line, not even with SQL outside the application.
            // INSTEAD OF runs in place of the statement, so the rows are never touched.
            migrationBuilder.Sql($@"
                CREATE TRIGGER [dbo].[{AuditLogConfiguration.PreventChangesTrigger}] ON [dbo].[AuditLogs]
                    INSTEAD OF UPDATE, DELETE
                AS
                BEGIN
                SET NOCOUNT ON;
                THROW 51000, N'Regels in de audit trail kunnen niet worden gewijzigd of verwijderd.', 1;
                END");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql($"DROP TRIGGER IF EXISTS [dbo].[{AuditLogConfiguration.PreventChangesTrigger}];");

            migrationBuilder.DropTable(
                name: "AuditLogs");
        }
    }
}
