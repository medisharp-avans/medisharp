using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddResearchResultConfigurations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attachments_Referrals_ReferralId",
                table: "Attachments");

            migrationBuilder.AlterColumn<int>(
                name: "ReferralId",
                table: "Attachments",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "ResearchResultId",
                table: "Attachments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UploadedAt",
                table: "Attachments",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.CreateTable(
                name: "research_results",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    entered_by_id = table.Column<int>(type: "int", nullable: false),
                    patient_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    type = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    note = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    value = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    released_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_research_results", x => x.id);
                    table.CheckConstraint("CK_research_results_status", "[status] IN ('Concept', 'Definitief')");
                    table.ForeignKey(
                        name: "FK_research_results_Patients_patient_id",
                        column: x => x.patient_id,
                        principalTable: "Patients",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_research_results_Users_entered_by_id",
                        column: x => x.entered_by_id,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_ResearchResultId",
                table: "Attachments",
                column: "ResearchResultId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Attachments_SingleParent",
                table: "Attachments",
                sql: "[ReferralId] IS NULL OR [ResearchResultId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_research_results_entered_by_id",
                table: "research_results",
                column: "entered_by_id");

            migrationBuilder.CreateIndex(
                name: "IX_research_results_patient_id",
                table: "research_results",
                column: "patient_id");

            migrationBuilder.AddForeignKey(
                name: "FK_Attachments_Referrals_ReferralId",
                table: "Attachments",
                column: "ReferralId",
                principalTable: "Referrals",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_Attachments_research_results_ResearchResultId",
                table: "Attachments",
                column: "ResearchResultId",
                principalTable: "research_results",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attachments_Referrals_ReferralId",
                table: "Attachments");

            migrationBuilder.DropForeignKey(
                name: "FK_Attachments_research_results_ResearchResultId",
                table: "Attachments");

            migrationBuilder.DropTable(
                name: "research_results");

            migrationBuilder.DropIndex(
                name: "IX_Attachments_ResearchResultId",
                table: "Attachments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Attachments_SingleParent",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "ResearchResultId",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "UploadedAt",
                table: "Attachments");

            migrationBuilder.AlterColumn<int>(
                name: "ReferralId",
                table: "Attachments",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Attachments_Referrals_ReferralId",
                table: "Attachments",
                column: "ReferralId",
                principalTable: "Referrals",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
