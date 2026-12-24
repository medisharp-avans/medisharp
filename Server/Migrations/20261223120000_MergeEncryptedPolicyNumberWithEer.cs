using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Server.Data;

#nullable disable

namespace Server.Migrations
{
    /// <summary>
    /// Brings the patient policy number in line with the encrypted model after the EER migrations:
    /// those re-added the plain "PolicyNumber" column, which was replaced by "EncryptedPolicyNumber".
    /// Written so it works on a database that already has either column.
    /// </summary>
    [DbContext(typeof(AppDbContext))]
    [Migration("20261223120000_MergeEncryptedPolicyNumberWithEer")]
    public partial class MergeEncryptedPolicyNumberWithEer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH('Patients', 'EncryptedPolicyNumber') IS NULL
                    ALTER TABLE [Patients] ADD [EncryptedPolicyNumber] nvarchar(500) NULL;
                """);

            migrationBuilder.Sql("""
                IF COL_LENGTH('Patients', 'PolicyNumber') IS NOT NULL
                    ALTER TABLE [Patients] DROP COLUMN [PolicyNumber];
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH('Patients', 'PolicyNumber') IS NULL
                    ALTER TABLE [Patients] ADD [PolicyNumber] nvarchar(30) NULL;
                """);
        }
    }
}
