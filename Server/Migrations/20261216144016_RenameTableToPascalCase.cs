using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class RenameTableToPascalCase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attachments_research_results_ResearchResultId",
                table: "Attachments");

            migrationBuilder.DropForeignKey(
                name: "FK_research_results_Patients_patient_id",
                table: "research_results");

            migrationBuilder.DropForeignKey(
                name: "FK_research_results_Users_entered_by_id",
                table: "research_results");

            migrationBuilder.DropPrimaryKey(
                name: "PK_research_results",
                table: "research_results");

            migrationBuilder.RenameTable(
                name: "research_results",
                newName: "ResearchResults");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ResearchResults",
                table: "ResearchResults",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_Attachments_ResearchResults_ResearchResultId",
                table: "Attachments",
                column: "ResearchResultId",
                principalTable: "ResearchResults",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_ResearchResults_Patients_patient_id",
                table: "ResearchResults",
                column: "patient_id",
                principalTable: "Patients",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_ResearchResults_Users_entered_by_id",
                table: "ResearchResults",
                column: "entered_by_id",
                principalTable: "Users",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attachments_ResearchResults_ResearchResultId",
                table: "Attachments");

            migrationBuilder.DropForeignKey(
                name: "FK_ResearchResults_Patients_patient_id",
                table: "ResearchResults");

            migrationBuilder.DropForeignKey(
                name: "FK_ResearchResults_Users_entered_by_id",
                table: "ResearchResults");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ResearchResults",
                table: "ResearchResults");

            migrationBuilder.RenameTable(
                name: "ResearchResults",
                newName: "research_results");

            migrationBuilder.AddPrimaryKey(
                name: "PK_research_results",
                table: "research_results",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_Attachments_research_results_ResearchResultId",
                table: "Attachments",
                column: "ResearchResultId",
                principalTable: "research_results",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_research_results_Patients_patient_id",
                table: "research_results",
                column: "patient_id",
                principalTable: "Patients",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_research_results_Users_entered_by_id",
                table: "research_results",
                column: "entered_by_id",
                principalTable: "Users",
                principalColumn: "Id");
        }
    }
}
