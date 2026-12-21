
using Microsoft.EntityFrameworkCore;
using Server.Data;
using Server.Models;
using Server.Models.Enums;
using Server.Tests.Utils;

namespace Server.Tests.TestDb.DataInitializers
{
    /// <summary>
    /// Provides shared test data for the different test data initializers.
    /// </summary>
    public class BaseTestDataInitializer
    {
        /// <summary>
        /// Seeds the shared test data and then allows derived initializers to add extra data.
        /// </summary>
        public async Task SeedAsync(DbContext context)
        {
            var data = await SeedBaseDataAsync(context);

            await SeedExtraDataAsync(context, data);

            context.ChangeTracker.Clear();
        }

        /// <summary>
        /// Creates and saves the shared users, patients, specialists,
        /// treatment codes and referrals.
        /// </summary>
        protected async Task<TestSeedData> SeedBaseDataAsync(DbContext context)
        {
            var db = (AppDbContext)context;
            // Users
            var patientUser1 = TestDbInitializer.CreateUser(
                "Jan", "Jansen",
                "jan.jansen@test.nl", UserRole.Patient);

            var gpUser = TestDbInitializer.CreateUser(
                "Dr.", "Visser",
                "visser@test.nl", UserRole.Huisarts);

            var specialistUser1 = TestDbInitializer.CreateUser(
                "Dr.", "De Vries",
                "devries@test.nl", UserRole.Specialist);

            var patientUser2 = TestDbInitializer.CreateUser(
                "Piet", "Pietersen",
                "piet.pietersen@test.nl", UserRole.Patient);

            var patientUser3 = TestDbInitializer.CreateUser(
                "Anna", "de Boer",
                "anna.deboer@test.nl", UserRole.Patient);

            var specialistUser2 = TestDbInitializer.CreateUser(
                "Dr.", "Bakker",
                "bakker@test.nl", UserRole.Specialist);

            var specialistUser3 = TestDbInitializer.CreateUser(
                "Dr.", "Smit",
                "smit@test.nl", UserRole.Specialist);

            var employeeUser1 = TestDbInitializer.CreateUser(
                "Medewerker", "A",
                "medewerker.a@test.nl", UserRole.Ziekenhuismedewerker);

            var employeeUser2 = TestDbInitializer.CreateUser(
                "Medewerker", "B",
                "medewerker.b@test.nl", UserRole.Ziekenhuismedewerker);

            var adminUser = TestDbInitializer.CreateUser(
                "Beheerder", "Een",
                "beheerder1@test.nl", UserRole.Systeembeheerder);

            context.Set<User>().AddRange(
                patientUser1,
                gpUser,
                specialistUser1,
                patientUser2,
                patientUser3,
                specialistUser2,
                specialistUser3,
                employeeUser1,
                employeeUser2,
                adminUser
            );

            // General practitioner
            var generalPractitioner = new GeneralPractitioner
            {
                User = gpUser
            };

            context.Set<GeneralPractitioner>().Add(generalPractitioner);

            // Specialists
            var specialist1 = new Specialist
            {
                User = specialistUser1,
                Specialism = Specialism.KNO
            };

            var specialist2 = new Specialist
            {
                User = specialistUser2,
                Specialism = Specialism.KNO
            };

            var specialist3 = new Specialist
            {
                User = specialistUser3,
                Specialism = Specialism.Cardiologie
            };

            context.Set<Specialist>().AddRange(
                specialist1,
                specialist2,
                specialist3
            );

            // Patients
            var patient1 = new Patient
            {
                User = patientUser1,
                Email = patientUser1.Email,
                Bsn = "111222333",
                PhoneNumber = "0612345678",
                Address = "Teststraat 1",
                City = "Utrecht",
                GeneralPractitioner = generalPractitioner,
                HasInsurance = true,
                EncryptedPolicyNumber = TestEncryptionService.Encrypt(db, "PATIENT-1", "PatientPolicyNumbers")
            };

            var patient2 = new Patient
            {
                User = patientUser2,
                Email = patientUser2.Email,
                Bsn = "111222334",
                PhoneNumber = "0612345679",
                Address = "Teststraat 2",
                City = "Utrecht",
                GeneralPractitioner = generalPractitioner,
                HasInsurance = true,
                EncryptedPolicyNumber = TestEncryptionService.Encrypt(db, "PATIENT-2", "PatientPolicyNumbers")
            };

            var patient3 = new Patient
            {
                User = patientUser3,
                Email = patientUser3.Email,
                Bsn = "111222335",
                PhoneNumber = "0612345680",
                Address = "Teststraat 3",
                City = "Utrecht",
                GeneralPractitioner = generalPractitioner,
                HasInsurance = true,
                EncryptedPolicyNumber = TestEncryptionService.Encrypt(db, "PATIENT-3", "PatientPolicyNumbers")
            };

            context.Set<Patient>().AddRange(
                patient1,
                patient2,
                patient3
            );

            // Treatment codes
            var cardiologyCode = new TreatmentCode
            {
                Code = "ABC123",
                Description = "Consult cardiologie",
                Specialism = Specialism.Cardiologie,
                DurationInQuarters = 2,
                Cost = 100.00m,
                IsActive = true
            };

            var dermatologyCode = new TreatmentCode
            {
                Code = "DER001",
                Description = "Consult dermatologie",
                Specialism = Specialism.Dermatologie,
                DurationInQuarters = 1,
                Cost = 60.00m,
                IsActive = true
            };

            var knoCode = new TreatmentCode
            {
                Code = "KNO002",
                Description = "Uitgebreid consult KNO",
                Specialism = Specialism.KNO,
                DurationInQuarters = 4,
                Cost = 180.00m,
                IsActive = true
            };

            context.Set<TreatmentCode>().AddRange(
                cardiologyCode,
                dermatologyCode,
                knoCode
            );

            // Referrals
            var referral1 = new Referral
            {
                Patient = patient1,
                GeneralPractitioner = generalPractitioner,
                Specialism = Specialism.Cardiologie,
                Reason = "Pijn op de borst",
                Questionnaire = string.Empty,
                Urgency = ReferralUrgency.Regulier,
                TreatmentCode = cardiologyCode.Code,
                TreatmentCodeDetails = cardiologyCode,
                Status = ReferralStatus.Open,
                CreatedAt = new DateTime(2026, 1, 1, 9, 0, 0)
            };

            var referral2 = new Referral
            {
                Patient = patient1,
                GeneralPractitioner = generalPractitioner,
                Specialism = Specialism.Dermatologie,
                Reason = "Huiduitslag",
                Questionnaire = string.Empty,
                Urgency = ReferralUrgency.Regulier,
                TreatmentCode = dermatologyCode.Code,
                TreatmentCodeDetails = dermatologyCode,
                Status = ReferralStatus.Open,
                CreatedAt = new DateTime(2026, 1, 2, 9, 0, 0)
            };

            context.Set<Referral>().AddRange(referral1, referral2);

            await context.SaveChangesAsync();

            return new TestSeedData
            {
                PatientUser1 = patientUser1,
                PatientUser2 = patientUser2,
                PatientUser3 = patientUser3,

                GeneralPractitionerUser = gpUser,

                SpecialistUser1 = specialistUser1,
                SpecialistUser2 = specialistUser2,
                SpecialistUser3 = specialistUser3,

                EmployeeUser1 = employeeUser1,
                EmployeeUser2 = employeeUser2,
                AdminUser = adminUser,

                GeneralPractitioner = generalPractitioner,

                Specialist1 = specialist1,
                Specialist2 = specialist2,
                Specialist3 = specialist3,

                Patient1 = patient1,
                Patient2 = patient2,
                Patient3 = patient3,

                CardiologyCode = cardiologyCode,
                DermatologyCode = dermatologyCode,
                KnoCode = knoCode,

                Referral1 = referral1,
                Referral2 = referral2
            };
        }

        /// <summary>
        /// Allows derived initializers to add test-specific data.
        /// </summary>
        protected virtual Task SeedExtraDataAsync(
            DbContext context,
            TestSeedData data)
        {
            return Task.CompletedTask;
        }
    }
}
