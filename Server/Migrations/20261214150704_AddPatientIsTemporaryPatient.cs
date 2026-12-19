using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddPatientIsTemporaryPatient : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsTemporaryPatient",
                table: "Patients",
                type: "bit",
                nullable: false,
                defaultValue: false);

            // Existing patients without an account must be marked before the constraint is added.
            migrationBuilder.Sql("UPDATE [Patients] SET [IsTemporaryPatient] = 1 WHERE [UserId] IS NULL;");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Patients_UserId_Temporary",
                table: "Patients",
                sql: "[IsTemporaryPatient] = 1 OR [UserId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Patients_UserId_Temporary",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "IsTemporaryPatient",
                table: "Patients");
        }
    }
}
