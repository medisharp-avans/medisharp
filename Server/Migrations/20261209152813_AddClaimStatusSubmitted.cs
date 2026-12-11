using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddClaimStatusSubmitted : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_claims_status",
                table: "claims");

            migrationBuilder.AddCheckConstraint(
                name: "CK_claims_status",
                table: "claims",
                sql: "[status] IN (N'ToReview', N'ReadyToSend', N'Submitted', N'Processed', N'HandledManually')");

            // Claims that were already sent but not answered yet get the new status.
            migrationBuilder.Sql("UPDATE [claims] SET [status] = N'Submitted' WHERE [status] = N'ReadyToSend' AND [submitted_at] IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE [claims] SET [status] = N'ReadyToSend' WHERE [status] = N'Submitted';");

            migrationBuilder.DropCheckConstraint(
                name: "CK_claims_status",
                table: "claims");

            migrationBuilder.AddCheckConstraint(
                name: "CK_claims_status",
                table: "claims",
                sql: "[status] IN (N'ToReview', N'ReadyToSend', N'Processed', N'HandledManually')");
        }
    }
}
