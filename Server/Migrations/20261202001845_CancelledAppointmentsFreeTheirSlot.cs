using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class CancelledAppointmentsFreeTheirSlot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Appointments_SpecialistId_StartTime",
                table: "Appointments");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Appointments",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_SpecialistId_StartTime",
                table: "Appointments",
                columns: new[] { "SpecialistId", "StartTime" },
                unique: true,
                filter: "[Status] <> N'Geannuleerd' AND [Status] <> N'TeLaatGeannuleerd'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The old index does not allow two appointments with the same specialist and start time, also when one is cancelled.
            // Stop before anything changes, so the appointments that were booked again in a cancelled slot are kept.
            migrationBuilder.Sql(@"
IF EXISTS (SELECT 1 FROM [Appointments] GROUP BY [SpecialistId], [StartTime] HAVING COUNT(*) > 1)
    THROW 50000, N'Rollback gestopt: er zijn afspraken met dezelfde specialist en starttijd (een geannuleerde afspraak waarvan het tijdslot opnieuw is geboekt). De oude unieke index staat dat niet toe. Verwijder of verplaats eerst die geannuleerde afspraken.', 1;");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_SpecialistId_StartTime",
                table: "Appointments");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "Appointments",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30);

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_SpecialistId_StartTime",
                table: "Appointments",
                columns: new[] { "SpecialistId", "StartTime" },
                unique: true);
        }
    }
}
