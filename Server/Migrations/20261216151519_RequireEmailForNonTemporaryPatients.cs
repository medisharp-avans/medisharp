using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class RequireEmailForNonTemporaryPatients : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Preserve an existing contact address and fill missing ones from the linked account.
            migrationBuilder.Sql("""
                UPDATE patient
                SET [Email] = account.[Email]
                FROM [dbo].[Patients] AS patient
                INNER JOIN [dbo].[Users] AS account ON account.[Id] = patient.[UserId]
                WHERE patient.[IsTemporaryPatient] = 0
                    AND NULLIF(LTRIM(RTRIM(patient.[Email])), N'') IS NULL
                    AND NULLIF(LTRIM(RTRIM(account.[Email])), N'') IS NOT NULL;

                IF EXISTS (
                    SELECT 1 FROM [dbo].[Patients]
                    WHERE [IsTemporaryPatient] = 0 AND NULLIF(LTRIM(RTRIM([Email])), N'') IS NULL
                )
                    THROW 50001, N'Een niet-tijdelijke patiënt heeft geen e-mailadres op het patiëntrecord of het gekoppelde account.', 1;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_Patients_UserId_Temporary",
                table: "Patients");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Patients_UserId_Temporary",
                table: "Patients",
                sql: "[IsTemporaryPatient] = 1 OR ([UserId] IS NOT NULL AND NULLIF(LTRIM(RTRIM([Email])), N'') IS NOT NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Patients_UserId_Temporary",
                table: "Patients");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Patients_UserId_Temporary",
                table: "Patients",
                sql: "[IsTemporaryPatient] = 1 OR [UserId] IS NOT NULL");
        }
    }
}
