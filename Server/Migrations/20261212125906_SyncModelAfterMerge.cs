using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class SyncModelAfterMerge : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_claim_lines_submitted_amount",
                table: "claim_lines");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_SpecialistId_StartTime",
                table: "Appointments");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Appointments",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_claim_lines_submitted_amount",
                table: "claim_lines",
                sql: "[submitted_amount] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_SpecialistId_StartTime",
                table: "Appointments",
                columns: new[] { "SpecialistId", "StartTime" },
                unique: true,
                filter: "[Status] <> N'Geannuleerd' AND [Status] <> N'TeLaatGeannuleerd'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

            migrationBuilder.DropCheckConstraint(
                name: "CK_claim_lines_submitted_amount",
                table: "claim_lines");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_SpecialistId_StartTime",
                table: "Appointments");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Appointments",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30);

            migrationBuilder.AddCheckConstraint(
                name: "CK_claim_lines_submitted_amount",
                table: "claim_lines",
                sql: "[submitted_amount] >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_SpecialistId_StartTime",
                table: "Appointments",
                columns: new[] { "SpecialistId", "StartTime" },
                unique: true);
        }
    }
}