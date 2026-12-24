using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AlignModelsWithEer : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Attachments_Referrals_ReferralId",
                table: "Attachments");

            migrationBuilder.DropTable(
                name: "ReferralOptions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_claims_submitted_at",
                table: "claims");

            migrationBuilder.DropColumn(
                name: "Address",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "City",
                table: "Patients");

            // The check on the policy number reads HasInsurance, so it has to go first (the merge migration at the end handles the rest).
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = 'CK_Patients_PolicyNumber' AND parent_object_id = OBJECT_ID('Patients'))
                    ALTER TABLE [Patients] DROP CONSTRAINT [CK_Patients_PolicyNumber];
                """);

            migrationBuilder.DropColumn(
                name: "HasInsurance",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "submitted_at",
                table: "claims");

            migrationBuilder.AlterColumn<string>(
                name: "PasswordHash",
                table: "Users",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Users",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeactivatedAt",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NamePrefix",
                table: "Users",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PhoneNumber",
                table: "Users",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TwoFactorEnabled",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "ClinicalQuestion",
                table: "Referrals",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            // Postcodes are stored as 1234AB.
            migrationBuilder.Sql("""
                UPDATE Patients SET PostalCode = UPPER(REPLACE(PostalCode, N' ', N''));
                """);

            migrationBuilder.AlterColumn<string>(
                name: "PostalCode",
                table: "Patients",
                type: "nchar(6)",
                fixedLength: true,
                maxLength: 6,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(12)",
                oldMaxLength: 12,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "PhoneNumber",
                table: "Patients",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NamePrefix",
                table: "Patients",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "LastName",
                table: "Patients",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "HouseNumber",
                table: "Patients",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "FirstName",
                table: "Patients",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "invoice_datetime",
                table: "invoices",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AlterColumn<string>(
                name: "UserEmail",
                table: "AuditLogs",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<int>(
                name: "ReferralId",
                table: "Attachments",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "ContentType",
                table: "Attachments",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(127)",
                oldMaxLength: 127);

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

            migrationBuilder.AddColumn<int>(
                name: "UploadedById",
                table: "Attachments",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsLateCancellation",
                table: "Appointments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Type",
                table: "Appointments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Consult");

            migrationBuilder.CreateTable(
                name: "prescriptions",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    patient_id = table.Column<int>(type: "int", nullable: false),
                    specialist_id = table.Column<int>(type: "int", nullable: false),
                    medication_id = table.Column<int>(type: "int", nullable: false),
                    dosage = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    frequency = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    number_of_doses = table.Column<int>(type: "int", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    instructions = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_prescriptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_prescriptions_Patients_patient_id",
                        column: x => x.patient_id,
                        principalTable: "Patients",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_prescriptions_Specialists_specialist_id",
                        column: x => x.specialist_id,
                        principalTable: "Specialists",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_prescriptions_medications_medication_id",
                        column: x => x.medication_id,
                        principalTable: "medications",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "research_results",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    entered_by_id = table.Column<int>(type: "int", nullable: false),
                    patient_id = table.Column<int>(type: "int", nullable: false),
                    status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    type = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    value = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    released_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_research_results", x => x.id);
                    table.CheckConstraint("CK_research_results_status", "[status] IN (N'Concept', N'Definitief')");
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

            // Keep the data of the columns that are replaced.
            migrationBuilder.Sql("""
                UPDATE Users SET DeactivatedAt = SYSUTCDATETIME() WHERE IsActive = 0;
                UPDATE Referrals SET ClinicalQuestion = NULLIF(Questionnaire, N'');
                UPDATE invoices SET invoice_datetime = invoice_date;
                """);

            // Allergies were free text on the referral; they become allergies of the patient.
            migrationBuilder.Sql("""
                INSERT INTO allergies (patient_id, added_by_id, description, added_at)
                SELECT r.PatientId, g.UserId, LEFT(r.Allergies, 150), MIN(r.CreatedAt)
                FROM Referrals r JOIN GeneralPractitioners g ON g.Id = r.GeneralPractitionerId
                WHERE r.Allergies IN (N'Amoxicilline', N'Huisstofmijt', N'Kippenei', N'Koemelk', N'Latex', N'Pinda', N'Sesamzaad', N'Soja')
                GROUP BY r.PatientId, g.UserId, LEFT(r.Allergies, 150);
                """);

            // care_code already exists (AddAppointmentTreatmentCode) and becomes required. Missing codes come from
            // the referral, or from a treatment of the specialist when there is none.
            migrationBuilder.Sql("""
                UPDATE a SET care_code = COALESCE(a.care_code, r.TreatmentCode,
                    (SELECT TOP 1 t.Code FROM TreatmentCodes t WHERE t.Specialism = s.Specialism ORDER BY t.Code))
                FROM Appointments a
                JOIN Specialists s ON s.Id = a.SpecialistId
                LEFT JOIN Referrals r ON r.Id = a.ReferralId;
                UPDATE Appointments SET IsLateCancellation = 1 WHERE Status = N'TeLaatGeannuleerd';
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Appointments_TreatmentCodes_care_code",
                table: "Appointments");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_care_code",
                table: "Appointments");

            migrationBuilder.AlterColumn<string>(
                name: "care_code",
                table: "Appointments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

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

            // Existing attachments were uploaded by the GP who sent the referral.
            migrationBuilder.Sql("""
                UPDATE a SET UploadedById = g.UserId, UploadedAt = r.CreatedAt
                FROM Attachments a
                JOIN Referrals r ON r.Id = a.ReferralId
                JOIN GeneralPractitioners g ON g.Id = r.GeneralPractitionerId;
                """);

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Allergies",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "Questionnaire",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "invoice_date",
                table: "invoices");

            migrationBuilder.InsertData(
                table: "medications",
                columns: new[] { "id", "form", "is_active", "name", "strength" },
                values: new object[,]
                {
                    { 1, "Capsule", true, "Amoxicilline", "500 mg" },
                    { 2, "Tablet", true, "Ibuprofen", "400 mg" },
                    { 3, "Tablet", true, "Metformine", "500 mg" },
                    { 4, "Capsule", true, "Omeprazol", "20 mg" },
                    { 5, "Tablet", true, "Paracetamol", "500 mg" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Patients_Email",
                table: "Patients",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices",
                sql: "[due_date] >= CAST([invoice_datetime] AS date)");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_ResearchResultId",
                table: "Attachments",
                column: "ResearchResultId");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_UploadedById",
                table: "Attachments",
                column: "UploadedById");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Attachments_SingleParent",
                table: "Attachments",
                sql: "[ReferralId] IS NULL OR [ResearchResultId] IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_allergies_description",
                table: "allergies",
                sql: "[description] IN (N'Amoxicilline', N'Huisstofmijt', N'Kippenei', N'Koemelk', N'Latex', N'Pinda', N'Sesamzaad', N'Soja')");

            migrationBuilder.CreateIndex(
                name: "IX_prescriptions_medication_id",
                table: "prescriptions",
                column: "medication_id");

            migrationBuilder.CreateIndex(
                name: "IX_prescriptions_patient_id",
                table: "prescriptions",
                column: "patient_id");

            migrationBuilder.CreateIndex(
                name: "IX_prescriptions_specialist_id",
                table: "prescriptions",
                column: "specialist_id");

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
                name: "FK_Attachments_Users_UploadedById",
                table: "Attachments",
                column: "UploadedById",
                principalTable: "Users",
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
                name: "FK_Attachments_Users_UploadedById",
                table: "Attachments");

            migrationBuilder.DropForeignKey(
                name: "FK_Attachments_research_results_ResearchResultId",
                table: "Attachments");

            migrationBuilder.DropTable(
                name: "prescriptions");

            migrationBuilder.DropTable(
                name: "research_results");

            migrationBuilder.DropIndex(
                name: "IX_Patients_Email",
                table: "Patients");

            migrationBuilder.DropCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices");

            migrationBuilder.DropIndex(
                name: "IX_Attachments_ResearchResultId",
                table: "Attachments");

            migrationBuilder.DropIndex(
                name: "IX_Attachments_UploadedById",
                table: "Attachments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Attachments_SingleParent",
                table: "Attachments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_allergies_description",
                table: "allergies");

            migrationBuilder.DeleteData(
                table: "medications",
                keyColumn: "id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "medications",
                keyColumn: "id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "medications",
                keyColumn: "id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "medications",
                keyColumn: "id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "medications",
                keyColumn: "id",
                keyValue: 5);

            migrationBuilder.DropColumn(
                name: "DeactivatedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "NamePrefix",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PhoneNumber",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "TwoFactorEnabled",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ClinicalQuestion",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "invoice_datetime",
                table: "invoices");

            migrationBuilder.DropColumn(
                name: "ResearchResultId",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "UploadedAt",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "UploadedById",
                table: "Attachments");

            migrationBuilder.DropColumn(
                name: "IsLateCancellation",
                table: "Appointments");

            migrationBuilder.DropForeignKey(
                name: "FK_Appointments_TreatmentCodes_care_code",
                table: "Appointments");

            migrationBuilder.DropIndex(
                name: "IX_Appointments_care_code",
                table: "Appointments");

            migrationBuilder.AlterColumn<string>(
                name: "care_code",
                table: "Appointments",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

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

            migrationBuilder.DropColumn(
                name: "Type",
                table: "Appointments");

            migrationBuilder.AlterColumn<string>(
                name: "PasswordHash",
                table: "Users",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(256)",
                oldMaxLength: 256);

            migrationBuilder.AlterColumn<string>(
                name: "Email",
                table: "Users",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(254)",
                oldMaxLength: 254);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Users",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Allergies",
                table: "Referrals",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Questionnaire",
                table: "Referrals",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<string>(
                name: "PostalCode",
                table: "Patients",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nchar(6)",
                oldFixedLength: true,
                oldMaxLength: 6,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "PhoneNumber",
                table: "Patients",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "NamePrefix",
                table: "Patients",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "LastName",
                table: "Patients",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "HouseNumber",
                table: "Patients",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(10)",
                oldMaxLength: 10,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "FirstName",
                table: "Patients",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Patients",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "City",
                table: "Patients",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "HasInsurance",
                table: "Patients",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "invoice_date",
                table: "invoices",
                type: "date",
                nullable: false,
                defaultValue: new DateOnly(1, 1, 1));

            migrationBuilder.AddColumn<DateTime>(
                name: "submitted_at",
                table: "claims",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "UserEmail",
                table: "AuditLogs",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(254)",
                oldMaxLength: 254);

            migrationBuilder.AlterColumn<int>(
                name: "ReferralId",
                table: "Attachments",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "ContentType",
                table: "Attachments",
                type: "nvarchar(127)",
                maxLength: 127,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.CreateTable(
                name: "ReferralOptions",
                columns: table => new
                {
                    Category = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReferralOptions", x => new { x.Category, x.Name });
                });

            migrationBuilder.InsertData(
                table: "ReferralOptions",
                columns: new[] { "Category", "Name" },
                values: new object[,]
                {
                    { "Allergy", "Amoxicilline" },
                    { "Allergy", "Huisstofmijt" },
                    { "Allergy", "Kippenei" },
                    { "Allergy", "Koemelk" },
                    { "Allergy", "Latex" },
                    { "Allergy", "Pinda" },
                    { "Allergy", "Sesamzaad" },
                    { "Allergy", "Soja" },
                    { "Medication", "Amoxicilline" },
                    { "Medication", "Ibuprofen" },
                    { "Medication", "Metformine" },
                    { "Medication", "Omeprazol" },
                    { "Medication", "Paracetamol" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_invoices_due_date",
                table: "invoices",
                sql: "[due_date] >= [invoice_date]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_claims_submitted_at",
                table: "claims",
                sql: "[submitted_at] IS NULL OR [submitted_at] >= [created_at]");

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
