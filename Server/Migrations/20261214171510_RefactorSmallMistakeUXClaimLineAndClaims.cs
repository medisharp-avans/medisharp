using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class RefactorSmallMistakeUXClaimLineAndClaims : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_claims_patient_open",
                table: "claims");

            migrationBuilder.RenameIndex(
                name: "IX_claim_lines_appointment_id",
                table: "claim_lines",
                newName: "UX_claim_lines_appointment_id");

            migrationBuilder.CreateIndex(
                name: "IX_claims_patient_id",
                table: "claims",
                column: "patient_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_claims_patient_id",
                table: "claims");

            migrationBuilder.RenameIndex(
                name: "UX_claim_lines_appointment_id",
                table: "claim_lines",
                newName: "IX_claim_lines_appointment_id");

            migrationBuilder.CreateIndex(
                name: "UX_claims_patient_open",
                table: "claims",
                column: "patient_id",
                unique: true,
                filter: "[status] = 'ToReview'");
        }
    }
}
