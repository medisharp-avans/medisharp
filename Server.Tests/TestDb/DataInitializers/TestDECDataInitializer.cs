using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Services.Interfaces;
using Server.Tests.Utils;
using Server.Models.Claims;
using Server.Models.Enums;
using Server.Models.Enums.Claims;
using Server.Data;

namespace Server.Tests.TestDb.DataInitializers
{
    /// <summary>
    /// Fills the empty test database with the fixed claims of the DEC test cases:
    /// four claims (POLIS-AAA to POLIS-DDD, letters only so a search on a claim number never matches them), two of them reviewed by Sanne Medewerker.
    /// </summary>
    public static class TestDECDataInitializer
    {
        public static readonly DateTime Now = new(2026, 11, 26, 12, 0, 0, DateTimeKind.Utc);
        public static readonly IEncryptionService EncryptionService =
            TestEncryptionService.Instance;

        public static async Task SeedAsync(DbContext context)
        {
            var db = (AppDbContext)context;
            // Users
            var janUser = CreateUser("jan.jansen", "Jan", "Jansen", UserRole.Patient);
            var emmaUser = CreateUser("emma.devries", "Emma", "de Vries", UserRole.Patient);
            var pietUser = CreateUser("piet.bakker", "Piet", "Bakker", UserRole.Patient);
            var gpUser = CreateUser("huisarts.visser", "Dr.", "Visser", UserRole.Huisarts);
            var specialistUser = CreateUser("dr.devries", "Dr.", "De Vries", UserRole.Specialist);
            var staffUser = CreateUser("sanne.medewerker", "Sanne", "Medewerker", UserRole.Administratiemedewerker);

            context.Set<User>().AddRange(janUser, emmaUser, pietUser, gpUser, specialistUser, staffUser);
            await context.SaveChangesAsync();

            // General practitioner, specialist and administration employee
            var gp = new GeneralPractitioner { UserId = gpUser.Id };
            var specialist = new Specialist { UserId = specialistUser.Id, Specialism = Specialism.Cardiologie };
            var staff = new AdministrationEmployee { UserId = staffUser.Id };

            context.Set<GeneralPractitioner>().Add(gp);
            context.Set<Specialist>().Add(specialist);
            context.Set<AdministrationEmployee>().Add(staff);
            await context.SaveChangesAsync();

            // Patients
            var jan = CreatePatient(db, janUser, gp, "100000001", "PATIENT-JAN");
            var emma = CreatePatient(db, emmaUser, gp, "100000002", "PATIENT-EMMA");
            var piet = CreatePatient(db, pietUser, gp, "100000003", "PATIENT-PIET");

            context.Set<Patient>().AddRange(jan, emma, piet);
            await context.SaveChangesAsync();

            // Treatment and referrals for the seed appointments (every claim line needs an appointment with a treatment)
            var seedTreatment = new TreatmentCode
            {
                Code = "DEC-SEED",
                Description = "Consult cardiologie",
                Specialism = Specialism.Cardiologie,
                DurationInQuarters = 1,
                Cost = 75m
            };
            context.Set<TreatmentCode>().Add(seedTreatment);
            await context.SaveChangesAsync();

            // One referral per appointment (a referral has at most one appointment)
            var referrals = Enumerable.Range(1, 5)
                .Select(_ => new Referral
                {
                    PatientId = jan.Id,
                    GeneralPractitionerId = gp.Id,
                    Specialism = Specialism.Cardiologie,
                    Reason = "Seed",
                    TreatmentCode = seedTreatment.Code
                })
                .ToList();
            context.Set<Referral>().AddRange(referrals);
            await context.SaveChangesAsync();

            // Completed appointments: one per claim line, because an appointment is claimed at most once
            var appointments = Enumerable.Range(1, 5)
                .Select(day => new Appointment
                {
                    PatientId = jan.Id,
                    SpecialistId = specialist.Id,
                    ReferralId = referrals[day - 1].Id,
                    TreatmentCode = seedTreatment.Code,
                    StartTime = Now.Date.AddDays(-day).AddHours(9),
                    EndTime = Now.Date.AddDays(-day).AddHours(10),
                    Status = AppointmentStatus.Voltooid
                })
                .ToList();

            context.Set<Appointment>().AddRange(appointments);
            await context.SaveChangesAsync();

            // Claims, saved one by one: the claim id is the claim number, so the order of inserting matters.
            Claim[] claims =
            [
                Submitted(staff, CreateClaim(db, "POLIS-AAA", jan, ClaimStatus.Processed, lastModifiedDaysAgo: 0, staff, (appointments[0], 75m)), daysAgo: 8),
                // Submitted before, then rejected by the insurer and back to review.
                Submitted(staff, CreateClaim(db, "POLIS-BBB", emma, ClaimStatus.ToReview, lastModifiedDaysAgo: 5, null, (appointments[1], 300m), (appointments[2], 120m)), daysAgo: 3),
                CreateClaim(db, "POLIS-CCC", piet, ClaimStatus.ReadyToSend, lastModifiedDaysAgo: 1, staff, (appointments[3], 45m)),
                CreateClaim(db, "POLIS-DDD", jan, ClaimStatus.ToReview, lastModifiedDaysAgo: 1, null, (appointments[4], 35m))
            ];
            foreach (var claim in claims)
            {
                context.Set<Claim>().Add(claim);
                await context.SaveChangesAsync();
            }
        }

        private static User CreateUser(
            string username,
            string firstName,
            string lastName,
            UserRole role)
        {
            var user = TestDbInitializer.CreateUser(
                firstName,
                lastName,
                $"{username}@test.nl",
                role);

            return user;
        }

        private static Patient CreatePatient(AppDbContext db, User user, GeneralPractitioner gp, string bsn, string policyNumber) => new()
        {
            UserId = user.Id,
            Email = user.Email,
            Bsn = bsn,
            PhoneNumber = "0612345678",
            GeneralPractitionerId = gp.Id,
            EncryptedPolicyNumber = TestEncryptionService.Encrypt(db, policyNumber,"PatientPolicyNumbers")
        };

        private static Claim CreateClaim(
        AppDbContext db,
        string policyNumber,
        Patient patient,
        ClaimStatus status,
        int lastModifiedDaysAgo,
        AdministrationEmployee? reviewedBy,
        params (Appointment Appointment, decimal Amount)[] lines) => new()
        {
            PatientId = patient.Id,
            EncryptedPolicyNumber = TestEncryptionService.Encrypt(
            db,
            policyNumber,
            "ClaimPolicyNumbers"),
            Status = status,
            ReviewedById = reviewedBy?.Id,
            CreatedAt = Now.AddDays(-10),
            LastModifiedAt = Now.AddDays(-lastModifiedDaysAgo),
            ClaimLines = [.. lines.Select(l => new ClaimLine
        {
            AppointmentId = l.Appointment.Id,
            SubmittedAmount = l.Amount
        })]
        };
        private static Claim Submitted(AdministrationEmployee sender, Claim claim, int daysAgo)
        {
            claim.Batch = new ClaimBatch { SentById = sender.Id, SubmittedAt = Now.AddDays(-daysAgo) };
            return claim;
        }
    }
}
