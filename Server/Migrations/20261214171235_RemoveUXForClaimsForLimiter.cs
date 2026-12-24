using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class RemoveUXForClaimsForLimiter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "UX_claim_lines_appointment_id",
                table: "claim_lines",
                newName: "IX_claim_lines_appointment_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameIndex(
                name: "IX_claim_lines_appointment_id",
                table: "claim_lines",
                newName: "UX_claim_lines_appointment_id");
        }
    }
}
