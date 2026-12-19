using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddAppointmentTreatmentCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "care_code",
                table: "Appointments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'
                UPDATE appointment
                SET care_code = referral.TreatmentCode
                FROM dbo.Appointments AS appointment
                INNER JOIN dbo.Referrals AS referral ON referral.Id = appointment.ReferralId;
                ');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Appointments_care_code",
                table: "Appointments",
                column: "care_code");

            migrationBuilder.AddForeignKey(
                name: "FK_Appointments_TreatmentCodes_care_code",
                table: "Appointments",
                column: "care_code",
                principalTable: "TreatmentCodes",
                principalColumn: "Code");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Appointments_TreatmentCodes_care_code",
                table: "Appointments");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_care_code",
                table: "Appointments");

            migrationBuilder.DropColumn(
                name: "care_code",
                table: "Appointments");
        }
    }
}
