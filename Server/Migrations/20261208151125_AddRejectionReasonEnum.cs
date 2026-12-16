using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddRejectionReasonEnum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Lines answered before this migration hold the Dutch text of the insurer API; store the enum names instead.
            migrationBuilder.Sql("UPDATE claim_lines SET rejection_reason = N'PolicyCondition' WHERE rejection_reason = N'polisvoorwaarde'");
            migrationBuilder.Sql("UPDATE claim_lines SET rejection_reason = N'MaximumReached' WHERE rejection_reason = N'maximum bereikt'");
            migrationBuilder.Sql("UPDATE claim_lines SET rejection_reason = N'InvalidPolicyNumber' WHERE rejection_reason = N'polisnummer ongeldig'");
            migrationBuilder.Sql("UPDATE claim_lines SET rejection_reason = N'InvalidRequest' WHERE rejection_reason = N'ongeldige invoer'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_claim_lines_rejection_reason",
                table: "claim_lines",
                sql: "[rejection_reason] IS NULL OR [rejection_reason] IN (N'PolicyCondition', N'MaximumReached', N'InvalidPolicyNumber', N'InvalidRequest')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_claim_lines_rejection_reason",
                table: "claim_lines");
        }
    }
}
