using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class TrackPatientInvoiceDispatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_invoice_number",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_status",
                table: "invoices");

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices",
                sql: "([status] IN (N'Draft', N'Sending') AND [due_date] IS NULL) OR ([due_date] IS NOT NULL AND [due_date] >= CAST([invoice_datetime] AS date))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_invoice_number",
                table: "invoices",
                sql: "[status] IN (N'Draft', N'Sending') OR [invoice_number] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_status",
                table: "invoices",
                sql: "[status] IN (N'Open', N'Paid', N'SentToCollection', N'WrittenOff', N'Draft', N'Sending')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [invoices] WHERE [status] = N'Sending')
                    THROW 51000, 'Cannot roll back patient invoicing while delivery results are pending.', 1;
                """);

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_invoice_number",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_status",
                table: "invoices");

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
    }
}
