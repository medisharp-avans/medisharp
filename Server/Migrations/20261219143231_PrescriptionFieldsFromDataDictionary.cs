using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class PrescriptionFieldsFromDataDictionary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Prescriptions_PatientId_PrescribedAt",
                table: "Prescriptions");

            migrationBuilder.RenameColumn(
                name: "PrescribedAt",
                table: "Prescriptions",
                newName: "CreatedAt");

            migrationBuilder.AlterColumn<string>(
                name: "Dosage",
                table: "Prescriptions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EndDate",
                table: "Prescriptions",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Frequency",
                table: "Prescriptions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Instructions",
                table: "Prescriptions",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NumberOfDoses",
                table: "Prescriptions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SpecialistId",
                table: "Prescriptions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "StartDate",
                table: "Prescriptions",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_PatientId_StartDate",
                table: "Prescriptions",
                columns: new[] { "PatientId", "StartDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_SpecialistId",
                table: "Prescriptions",
                column: "SpecialistId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Prescriptions_EndDate",
                table: "Prescriptions",
                sql: "[EndDate] IS NULL OR [EndDate] >= [StartDate]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Prescriptions_NumberOfDoses",
                table: "Prescriptions",
                sql: "[NumberOfDoses] > 0");

            migrationBuilder.AddForeignKey(
                name: "FK_Prescriptions_Specialists_SpecialistId",
                table: "Prescriptions",
                column: "SpecialistId",
                principalTable: "Specialists",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Prescriptions_Specialists_SpecialistId",
                table: "Prescriptions");

            migrationBuilder.DropIndex(
                name: "IX_Prescriptions_PatientId_StartDate",
                table: "Prescriptions");

            migrationBuilder.DropIndex(
                name: "IX_Prescriptions_SpecialistId",
                table: "Prescriptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Prescriptions_EndDate",
                table: "Prescriptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Prescriptions_NumberOfDoses",
                table: "Prescriptions");

            migrationBuilder.DropColumn(
                name: "EndDate",
                table: "Prescriptions");

            migrationBuilder.DropColumn(
                name: "Frequency",
                table: "Prescriptions");

            migrationBuilder.DropColumn(
                name: "Instructions",
                table: "Prescriptions");

            migrationBuilder.DropColumn(
                name: "NumberOfDoses",
                table: "Prescriptions");

            migrationBuilder.DropColumn(
                name: "SpecialistId",
                table: "Prescriptions");

            migrationBuilder.DropColumn(
                name: "StartDate",
                table: "Prescriptions");

            migrationBuilder.RenameColumn(
                name: "CreatedAt",
                table: "Prescriptions",
                newName: "PrescribedAt");

            migrationBuilder.AlterColumn<string>(
                name: "Dosage",
                table: "Prescriptions",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Prescriptions_PatientId_PrescribedAt",
                table: "Prescriptions",
                columns: new[] { "PatientId", "PrescribedAt" });
        }
    }
}
