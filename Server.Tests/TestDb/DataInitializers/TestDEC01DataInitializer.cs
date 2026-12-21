using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Models.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Services.InterFaces;
using Server.Tests.Utils;

namespace Server.Tests.TestDb.DataInitializers
{
    /// <summary>
    /// Test data for the end-to-end tests of DEC-01: the shared base data plus an administration employee who can log in
    /// (Sanne Medewerker) and three claims of Jan Jansen, each with one consult cardiology (ABC123):
    /// POLIS-EEN and POLIS-TWEE are ready to send, POLIS-DRIE still has to be reviewed.
    /// </summary>
    public class TestDEC01DataInitializer : BaseTestDataInitializer
    {
        public const string StaffEmail = "sanne.medewerker@test.nl";
        public const string ReadyPolicy1 = "POLIS-EEN";
        public const string ReadyPolicy2 = "POLIS-TWEE";
        public const string ToReviewPolicy = "POLIS-DRIE";

        public static readonly IEncryptionService EncryptionService =
            TestEncryptionService.Instance;

        private static readonly DateTime FirstTreatment = new(2026, 10, 1, 9, 0, 0);

        protected override async Task SeedExtraDataAsync(DbContext context, TestSeedData data)
        {
            // Only the administration may submit claims, and the base data has no administration employee
            var staffUser = TestDbInitializer.CreateUser("Sanne", "Medewerker", StaffEmail, UserRole.Administratiemedewerker);
            var staff = new AdministrationEmployee { User = staffUser };
            context.Add(staff);

            context.AddRange(
                CreateClaim(context, data, ReadyPolicy1, ClaimStatus.ReadyToSend, staff, 0),
                CreateClaim(context, data, ReadyPolicy2, ClaimStatus.ReadyToSend, staff, 1),
                CreateClaim(context, data, ToReviewPolicy, ClaimStatus.ToReview, null, 2));

            await context.SaveChangesAsync();
        }

        /// <summary>
        /// A claim with one line: a completed consult with its own referral, because an appointment is claimed at most once.
        /// </summary>
        private static Claim CreateClaim(DbContext context, TestSeedData data, string policyNumber, ClaimStatus status,
            AdministrationEmployee? reviewedBy, int number)
        {
            var code = data.CardiologyCode;
            var start = FirstTreatment.AddDays(number);

            var appointment = new Appointment
            {
                Patient = data.Patient1,
                Specialist = data.Specialist3,
                StartTime = start,
                EndTime = start.AddMinutes(code.DurationInQuarters * 15),
                Status = AppointmentStatus.Voltooid,
                Referral = new Referral
                {
                    Patient = data.Patient1,
                    GeneralPractitioner = data.GeneralPractitioner,
                    Specialism = code.Specialism,
                    Reason = "Pijn op de borst",
                    Questionnaire = string.Empty,
                    Urgency = ReferralUrgency.Regulier,
                    TreatmentCode = code.Code,
                    Status = "Gepland",
                    CreatedAt = start.AddDays(-14)
                }
            };

            return new Claim
            {
                Patient = data.Patient1,
                // The API reads these claims in the end-to-end tests, so use the key ring of the test database.
                EncryptedPolicyNumber = TestEncryptionService.Encrypt((AppDbContext)context, policyNumber, "ClaimPolicyNumbers"),
                Status = status,
                ReviewedBy = reviewedBy,
                CreatedAt = start.AddDays(1),
                LastModifiedAt = start.AddDays(2),
                ClaimLines = [new ClaimLine { Appointment = appointment, SubmittedAmount = code.Cost }]
            };
        }
    }
}
