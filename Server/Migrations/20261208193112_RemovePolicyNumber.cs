using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class RemovePolicyNumber : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Guarded: the EER migrations (which run before this one) may already have removed the check on HasInsurance
            // or the plain policy number columns, depending on which branch the database came from.
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Patients_PolicyNumber' AND parent_object_id = OBJECT_ID('Patients'))
                    ALTER TABLE [Patients] DROP CONSTRAINT [CK_Patients_PolicyNumber];
                IF COL_LENGTH('Patients', 'PolicyNumber') IS NOT NULL
                    ALTER TABLE [Patients] DROP COLUMN [PolicyNumber];
                IF COL_LENGTH('claims', 'policy_number') IS NOT NULL
                    ALTER TABLE [claims] DROP COLUMN [policy_number];
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PolicyNumber",
                table: "Patients",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "policy_number",
                table: "claims",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "");
        }
    }
}
