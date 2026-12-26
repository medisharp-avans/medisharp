using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddDraftPatientInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_invoices_invoice_number",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_status",
                table: "invoices");

            migrationBuilder.AlterColumn<string>(
                name: "invoice_number",
                table: "invoices",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<DateOnly>(
                name: "due_date",
                table: "invoices",
                type: "date",
                nullable: true,
                oldClrType: typeof(DateOnly),
                oldType: "date");

            migrationBuilder.CreateIndex(
                name: "UX_invoices_invoice_number",
                table: "invoices",
                column: "invoice_number",
                unique: true,
                filter: "[invoice_number] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices",
                sql: "([status] = N'Draft' AND [due_date] IS NULL) OR ([due_date] IS NOT NULL AND [due_date] >= CAST([invoice_datetime] AS date))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_invoice_number",
                table: "invoices",
                sql: "[status] = N'Draft' OR [invoice_number] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_status",
                table: "invoices",
                sql: "[status] IN (N'Open', N'Paid', N'SentToCollection', N'WrittenOff', N'Draft')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [invoices] WHERE [status] = N'Draft')
                    THROW 51000, 'Cannot roll back patient invoicing while draft invoices exist.', 1;
                """);

            migrationBuilder.DropIndex(
                name: "UX_invoices_invoice_number",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_invoice_number",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_status",
                table: "invoices");

            migrationBuilder.AlterColumn<string>(
                name: "invoice_number",
                table: "invoices",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<DateOnly>(
                name: "due_date",
                table: "invoices",
                type: "date",
                nullable: false,
                oldClrType: typeof(DateOnly),
                oldType: "date",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_invoices_invoice_number",
                table: "invoices",
                column: "invoice_number",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices",
                sql: "[due_date] >= CAST([invoice_datetime] AS date)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_status",
                table: "invoices",
                sql: "[status] IN (N'Open', N'Paid', N'SentToCollection', N'WrittenOff')");
        }
    }
}
