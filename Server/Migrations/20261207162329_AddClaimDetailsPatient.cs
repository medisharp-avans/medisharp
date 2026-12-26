using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddClaimDetailsPatient : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_claims_patient_id",
                table: "claims");

            migrationBuilder.DropCheckConstraint(
                name: "CK_claim_lines_submitted_amount",
                table: "claim_lines");

            migrationBuilder.AddColumn<string>(
                name: "PolicyNumber",
                table: "Patients",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE [Patients] SET [HasInsurance] = 0 WHERE [PolicyNumber] IS NULL OR LEN([PolicyNumber]) = 0;");

            migrationBuilder.AddColumn<byte[]>(
                name: "row_version",
                table: "claims",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Patients_PolicyNumber",
                table: "Patients",
                sql: "[HasInsurance] = 0 OR ([PolicyNumber] IS NOT NULL AND LEN([PolicyNumber]) > 0)");

            migrationBuilder.CreateIndex(
                name: "UX_claims_patient_open",
                table: "claims",
                column: "patient_id",
                unique: true,
                filter: "[status] = 'ToReview'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_claim_lines_submitted_amount",
                table: "claim_lines",
                sql: "[submitted_amount] > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Patients_PolicyNumber",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "UX_claims_patient_open",
                table: "claims");

            migrationBuilder.DropCheckConstraint(
                name: "CK_claim_lines_submitted_amount",
                table: "claim_lines");

            migrationBuilder.DropColumn(
                name: "PolicyNumber",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "row_version",
                table: "claims");

            migrationBuilder.CreateIndex(
                name: "IX_claims_patient_id",
                table: "claims",
                column: "patient_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_claim_lines_submitted_amount",
                table: "claim_lines",
                sql: "[submitted_amount] >= 0");
        }
    }
}
