using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Server.Migrations
{
    /// <inheritdoc />
    public partial class AddSharedReferralIntake : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Patients_UserId",
                table: "Patients");

            migrationBuilder.AlterColumn<string>(
                name: "Reason",
                table: "Referrals",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(500)",
                oldMaxLength: 500);

            migrationBuilder.AddColumn<string>(
                name: "Allergies",
                table: "Referrals",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MedicalInformation",
                table: "Referrals",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Medication",
                table: "Referrals",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "UserId",
                table: "Patients",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AlterColumn<string>(
                name: "PhoneNumber",
                table: "Patients",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(20)",
                oldMaxLength: 20);

            migrationBuilder.AlterColumn<string>(
                name: "Bsn",
                table: "Patients",
                type: "varchar(9)",
                unicode: false,
                maxLength: 9,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(9)",
                oldMaxLength: 9);

            migrationBuilder.AddColumn<string>(
                name: "Email",
                table: "Patients",
                type: "nvarchar(254)",
                maxLength: 254,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FirstName",
                table: "Patients",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "HouseNumber",
                table: "Patients",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastName",
                table: "Patients",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NamePrefix",
                table: "Patients",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PostalCode",
                table: "Patients",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Attachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReferralId = table.Column<int>(type: "int", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(127)", maxLength: 127, nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    SizeInBytes = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Attachments_Referrals_ReferralId",
                        column: x => x.ReferralId,
                        principalTable: "Referrals",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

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

            migrationBuilder.InsertData(
                table: "TreatmentCodes",
                columns: new[] { "Code", "Cost", "Description", "DurationInQuarters", "Specialism" },
                values: new object[,]
                {
                    { "Z0001", 144m, "Consult hart", 3, "Cardiologie" },
                    { "Z0002", 51m, "Consult huid", 3, "Dermatologie" },
                    { "Z0003", 117m, "Consult longen", 2, "Longgeneeskunde" },
                    { "Z0004", 114m, "Consult ogen", 3, "Oogheelkunde" },
                    { "Z0005", 65m, "Consult oren", 3, "KNO" },
                    { "Z0006", 1084m, "Operatie knie", 2, "Orthopedie" },
                    { "Z0007", 2909m, "Operatie heup", 3, "Orthopedie" },
                    { "Z0008", 2572m, "Operatie hart", 4, "Cardiologie" },
                    { "Z0009", 2739m, "Operatie huid", 4, "Chirurgie" },
                    { "Z0010", 2903m, "Operatie rug", 3, "Orthopedie" },
                    { "Z0011", 187m, "Controle hart", 3, "Cardiologie" },
                    { "Z0012", 172m, "Controle huid", 4, "Dermatologie" },
                    { "Z0013", 72m, "Controle longen", 3, "Longgeneeskunde" },
                    { "Z0014", 96m, "Controle ogen", 3, "Oogheelkunde" },
                    { "Z0015", 150m, "Controle oren", 4, "KNO" },
                    { "Z0016", 609m, "MRI-scan hoofd", 2, "Radiologie" },
                    { "Z0017", 223m, "MRI-scan knie", 3, "Radiologie" },
                    { "Z0018", 314m, "MRI-scan rug", 3, "Radiologie" },
                    { "Z0019", 728m, "MRI-scan hart", 2, "Radiologie" },
                    { "Z0020", 395m, "MRI-scan buik", 2, "Radiologie" },
                    { "Z0021", 682m, "CT-scan hoofd", 3, "Radiologie" },
                    { "Z0022", 616m, "CT-scan knie", 3, "Radiologie" },
                    { "Z0023", 378m, "CT-scan rug", 3, "Radiologie" },
                    { "Z0024", 793m, "CT-scan hart", 3, "Radiologie" },
                    { "Z0025", 448m, "CT-scan buik", 4, "Radiologie" },
                    { "Z0026", 55m, "Bloedonderzoek algemeen", 1, "Laboratoriumgeneeskunde" },
                    { "Z0027", 92m, "Bloedonderzoek hormonen", 2, "Laboratoriumgeneeskunde" },
                    { "Z0028", 71m, "Bloedonderzoek infecties", 1, "Laboratoriumgeneeskunde" },
                    { "Z0029", 98m, "Bloedonderzoek suiker", 4, "Laboratoriumgeneeskunde" },
                    { "Z0030", 38m, "Bloedonderzoek cholesterol", 3, "Laboratoriumgeneeskunde" },
                    { "Z0031", 43m, "Fysiotherapie knie", 1, "Revalidatiegeneeskunde" },
                    { "Z0032", 70m, "Fysiotherapie rug", 3, "Revalidatiegeneeskunde" },
                    { "Z0033", 101m, "Fysiotherapie schouder", 2, "Revalidatiegeneeskunde" },
                    { "Z0034", 103m, "Fysiotherapie heup", 4, "Revalidatiegeneeskunde" },
                    { "Z0035", 93m, "Fysiotherapie nek", 1, "Revalidatiegeneeskunde" },
                    { "Z0036", 123m, "Psychologisch gesprek depressie", 4, "Psychiatrie" },
                    { "Z0037", 132m, "Psychologisch gesprek angst", 3, "Psychiatrie" },
                    { "Z0038", 72m, "Psychologisch gesprek trauma", 1, "Psychiatrie" },
                    { "Z0039", 172m, "Psychologisch gesprek burn-out", 3, "Psychiatrie" },
                    { "Z0040", 135m, "Psychologisch gesprek stress", 4, "Psychiatrie" },
                    { "Z0041", 32m, "Vaccinatie griep", 3, "Algemeen" },
                    { "Z0042", 57m, "Vaccinatie hepatitis", 2, "Algemeen" },
                    { "Z0043", 61m, "Vaccinatie tetanus", 1, "Algemeen" },
                    { "Z0044", 45m, "Vaccinatie covid", 2, "Algemeen" },
                    { "Z0045", 30m, "Vaccinatie HPV", 4, "Algemeen" },
                    { "Z0046", 55m, "Wondverzorging arm", 2, "Chirurgie" },
                    { "Z0047", 111m, "Wondverzorging been", 2, "Chirurgie" },
                    { "Z0048", 33m, "Wondverzorging hoofd", 2, "Chirurgie" },
                    { "Z0049", 56m, "Wondverzorging buik", 4, "Chirurgie" },
                    { "Z0050", 103m, "Wondverzorging rug", 4, "Chirurgie" },
                    { "Z0051", 100m, "Fysiotherapie rug", 1, "Revalidatiegeneeskunde" },
                    { "Z0052", 79m, "Fysiotherapie schouder", 4, "Revalidatiegeneeskunde" },
                    { "Z0053", 130m, "Wondverzorging rug", 4, "Chirurgie" },
                    { "Z0054", 76m, "Vaccinatie HPV", 4, "Algemeen" },
                    { "Z0055", 59m, "Vaccinatie hepatitis", 1, "Algemeen" },
                    { "Z0056", 105m, "Psychologisch gesprek stress", 1, "Psychiatrie" },
                    { "Z0057", 126m, "Consult ogen", 1, "Oogheelkunde" },
                    { "Z0058", 2829m, "Operatie rug", 1, "Orthopedie" },
                    { "Z0059", 222m, "MRI-scan buik", 2, "Radiologie" },
                    { "Z0060", 69m, "Controle huid", 3, "Dermatologie" },
                    { "Z0061", 616m, "MRI-scan hoofd", 1, "Radiologie" },
                    { "Z0062", 181m, "Controle longen", 4, "Longgeneeskunde" },
                    { "Z0063", 68m, "Bloedonderzoek algemeen", 4, "Laboratoriumgeneeskunde" },
                    { "Z0064", 65m, "Wondverzorging arm", 2, "Chirurgie" },
                    { "Z0065", 1272m, "Operatie hart", 4, "Cardiologie" },
                    { "Z0066", 72m, "Consult huid", 2, "Dermatologie" },
                    { "Z0067", 64m, "Psychologisch gesprek angst", 4, "Psychiatrie" },
                    { "Z0068", 719m, "CT-scan knie", 1, "Radiologie" },
                    { "Z0069", 96m, "Wondverzorging been", 1, "Chirurgie" },
                    { "Z0070", 2818m, "Operatie huid", 4, "Chirurgie" },
                    { "Z0071", 73m, "Consult hart", 2, "Cardiologie" },
                    { "Z0072", 110m, "Consult oren", 4, "KNO" },
                    { "Z0073", 42m, "Bloedonderzoek cholesterol", 3, "Laboratoriumgeneeskunde" },
                    { "Z0074", 192m, "Controle hart", 4, "Cardiologie" },
                    { "Z0075", 80m, "Vaccinatie griep", 4, "Algemeen" },
                    { "Z0076", 482m, "CT-scan rug", 4, "Radiologie" },
                    { "Z0077", 52m, "Bloedonderzoek hormonen", 2, "Laboratoriumgeneeskunde" },
                    { "Z0078", 47m, "Vaccinatie covid", 2, "Algemeen" },
                    { "Z0079", 104m, "Psychologisch gesprek trauma", 1, "Psychiatrie" },
                    { "Z0080", 781m, "MRI-scan hart", 2, "Radiologie" },
                    { "Z0081", 118m, "Fysiotherapie heup", 2, "Revalidatiegeneeskunde" },
                    { "Z0082", 441m, "MRI-scan knie", 1, "Radiologie" },
                    { "Z0083", 184m, "Psychologisch gesprek burn-out", 4, "Psychiatrie" },
                    { "Z0084", 453m, "CT-scan buik", 2, "Radiologie" },
                    { "Z0085", 76m, "Consult longen", 2, "Longgeneeskunde" },
                    { "Z0086", 572m, "CT-scan hoofd", 4, "Radiologie" },
                    { "Z0087", 69m, "Fysiotherapie knie", 1, "Revalidatiegeneeskunde" },
                    { "Z0088", 66m, "Wondverzorging buik", 4, "Chirurgie" },
                    { "Z0089", 598m, "MRI-scan rug", 4, "Radiologie" },
                    { "Z0090", 159m, "Psychologisch gesprek depressie", 2, "Psychiatrie" },
                    { "Z0091", 1128m, "Operatie knie", 3, "Orthopedie" },
                    { "Z0092", 102m, "Fysiotherapie nek", 4, "Revalidatiegeneeskunde" },
                    { "Z0093", 501m, "CT-scan hart", 1, "Radiologie" },
                    { "Z0094", 167m, "Controle ogen", 2, "Oogheelkunde" },
                    { "Z0095", 48m, "Bloedonderzoek suiker", 1, "Laboratoriumgeneeskunde" },
                    { "Z0096", 138m, "Controle oren", 1, "KNO" },
                    { "Z0097", 46m, "Wondverzorging hoofd", 1, "Chirurgie" },
                    { "Z0098", 46m, "Vaccinatie tetanus", 1, "Algemeen" },
                    { "Z0099", 738m, "Operatie heup", 1, "Orthopedie" },
                    { "Z0100", 37m, "Bloedonderzoek infecties", 4, "Laboratoriumgeneeskunde" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Referrals_Status_CreatedAt",
                table: "Referrals",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Patients_Bsn",
                table: "Patients",
                column: "Bsn",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Patients_LastName",
                table: "Patients",
                column: "LastName");

            migrationBuilder.CreateIndex(
                name: "IX_Patients_UserId",
                table: "Patients",
                column: "UserId",
                unique: true,
                filter: "[UserId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_ReferralId",
                table: "Attachments",
                column: "ReferralId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Attachments");

            migrationBuilder.DropTable(
                name: "ReferralOptions");

            migrationBuilder.DropIndex(
                name: "IX_Referrals_Status_CreatedAt",
                table: "Referrals");

            migrationBuilder.DropIndex(
                name: "IX_Patients_Bsn",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_LastName",
                table: "Patients");

            migrationBuilder.DropIndex(
                name: "IX_Patients_UserId",
                table: "Patients");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0001");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0002");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0003");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0004");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0005");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0006");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0007");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0008");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0009");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0010");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0011");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0012");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0013");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0014");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0015");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0016");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0017");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0018");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0019");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0020");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0021");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0022");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0023");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0024");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0025");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0026");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0027");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0028");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0029");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0030");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0031");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0032");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0033");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0034");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0035");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0036");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0037");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0038");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0039");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0040");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0041");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0042");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0043");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0044");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0045");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0046");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0047");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0048");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0049");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0050");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0051");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0052");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0053");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0054");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0055");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0056");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0057");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0058");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0059");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0060");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0061");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0062");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0063");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0064");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0065");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0066");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0067");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0068");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0069");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0070");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0071");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0072");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0073");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0074");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0075");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0076");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0077");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0078");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0079");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0080");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0081");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0082");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0083");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0084");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0085");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0086");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0087");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0088");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0089");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0090");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0091");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0092");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0093");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0094");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0095");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0096");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0097");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0098");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0099");

            migrationBuilder.DeleteData(
                table: "TreatmentCodes",
                keyColumn: "Code",
                keyValue: "Z0100");

            migrationBuilder.DropColumn(
                name: "Allergies",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "MedicalInformation",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "Medication",
                table: "Referrals");

            migrationBuilder.DropColumn(
                name: "Email",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "FirstName",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "HouseNumber",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "LastName",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "NamePrefix",
                table: "Patients");

            migrationBuilder.DropColumn(
                name: "PostalCode",
                table: "Patients");

            migrationBuilder.AlterColumn<string>(
                name: "Reason",
                table: "Referrals",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<int>(
                name: "UserId",
                table: "Patients",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "PhoneNumber",
                table: "Patients",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(32)",
                oldMaxLength: 32,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Bsn",
                table: "Patients",
                type: "nvarchar(9)",
                maxLength: 9,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(9)",
                oldUnicode: false,
                oldMaxLength: 9);

            migrationBuilder.CreateIndex(
                name: "IX_Patients_UserId",
                table: "Patients",
                column: "UserId",
                unique: true);
        }
    }
}
