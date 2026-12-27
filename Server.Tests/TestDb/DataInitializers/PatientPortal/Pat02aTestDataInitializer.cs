using Microsoft.EntityFrameworkCore;

namespace Server.Tests.TestDb.DataInitializers.PatientPortal
{
    /// <summary>
    /// Test data voor PAT-02a: de basisdata plus voorschrijvingen van Jan Jansen
    /// (een van vorige maand, een van vorig jaar en een van 12 jaar geleden) en een van Piet Pietersen.
    /// </summary>
    public class Pat02aTestDataInitializer : BaseTestDataInitializer
    {
        public const string Newest = "Metoprolol";
        public const string LastYear = "Ibuprofen";
        public const string TwelveYearsAgo = "Amoxicilline";
        public const string OtherPatient = "Omeprazol";

        protected override async Task SeedExtraDataAsync(DbContext context, TestSeedData data)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            // Reuse the seeded medications when they are there, otherwise add them
            var existing = await context.Set<Medication>().ToListAsync();
            Medication Med(string name) => existing.FirstOrDefault(m => m.Name == name) ?? new Medication { Name = name, Strength = "500 mg" };

            // Expres niet op volgorde toegevoegd, zodat de sortering echt getest wordt
            context.AddRange(
                Create(data.Patient1, data.Specialist1, Med(LastYear), today.AddYears(-1)),
                Create(data.Patient1, data.Specialist2, Med(TwelveYearsAgo), today.AddYears(-12)),
                Create(data.Patient1, data.Specialist1, Med(Newest), today.AddMonths(-1)),
                Create(data.Patient2, data.Specialist1, Med(OtherPatient), today.AddDays(-3)));

            await context.SaveChangesAsync();
        }

        private static Prescription Create(Patient patient, Specialist specialist, Medication medication, DateOnly start) => new()
        {
            Patient = patient,
            Specialist = specialist,
            Medication = medication,
            Dosage = "500 mg",
            Frequency = "2x per dag",
            NumberOfDoses = 14,
            StartDate = start,
            EndDate = start.AddDays(7),
            CreatedAt = start.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)
        };
    }
}
