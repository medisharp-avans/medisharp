using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <summary>
    /// Renames the table hospital_employees to administration_employees, with its primary key, index and foreign keys,
    /// so the database uses the same name as the AdministrationEmployee model. The data stays.
    /// </summary>
    public partial class RenameHospitalEmployeesToAdministrationEmployees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_hospital_employees_Users_user_id",
                table: "hospital_employees");

            migrationBuilder.DropForeignKey(
                name: "FK_claim_batches_hospital_employees_sent_by_id",
                table: "claim_batches");

            migrationBuilder.DropForeignKey(
                name: "FK_claims_hospital_employees_reviewed_by_id",
                table: "claims");

            migrationBuilder.DropPrimaryKey(
                name: "PK_hospital_employees",
                table: "hospital_employees");

            migrationBuilder.RenameTable(
                name: "hospital_employees",
                newName: "administration_employees");

            migrationBuilder.RenameIndex(
                name: "UX_hospital_employees_user_id",
                table: "administration_employees",
                newName: "UX_administration_employees_user_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_administration_employees",
                table: "administration_employees",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_administration_employees_Users_user_id",
                table: "administration_employees",
                column: "user_id",
                principalTable: "Users",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_claim_batches_administration_employees_sent_by_id",
                table: "claim_batches",
                column: "sent_by_id",
                principalTable: "administration_employees",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_claims_administration_employees_reviewed_by_id",
                table: "claims",
                column: "reviewed_by_id",
                principalTable: "administration_employees",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_administration_employees_Users_user_id",
                table: "administration_employees");

            migrationBuilder.DropForeignKey(
                name: "FK_claim_batches_administration_employees_sent_by_id",
                table: "claim_batches");

            migrationBuilder.DropForeignKey(
                name: "FK_claims_administration_employees_reviewed_by_id",
                table: "claims");

            migrationBuilder.DropPrimaryKey(
                name: "PK_administration_employees",
                table: "administration_employees");

            migrationBuilder.RenameTable(
                name: "administration_employees",
                newName: "hospital_employees");

            migrationBuilder.RenameIndex(
                name: "UX_administration_employees_user_id",
                table: "hospital_employees",
                newName: "UX_hospital_employees_user_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_hospital_employees",
                table: "hospital_employees",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_hospital_employees_Users_user_id",
                table: "hospital_employees",
                column: "user_id",
                principalTable: "Users",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_claim_batches_hospital_employees_sent_by_id",
                table: "claim_batches",
                column: "sent_by_id",
                principalTable: "hospital_employees",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_claims_hospital_employees_reviewed_by_id",
                table: "claims",
                column: "reviewed_by_id",
                principalTable: "hospital_employees",
                principalColumn: "id");
        }
    }
}
