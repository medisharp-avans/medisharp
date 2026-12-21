using Microsoft.EntityFrameworkCore;
using Server.Repositories;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration.PatientPortal
{
    /// <summary>
    /// Integratietests voor PAT-02a: een patiënt ziet zijn eigen voorschrijvingen.
    /// Gebruikt de seed: Jan Jansen en Piet Pietersen als patiënt.
    /// </summary>
    [TestClass]
    public class PrescriptionRepositoryTests : DatabaseTestBase
    {
        private PrescriptionRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestInitialize]
        public void CreateSut()
        {
            _sut = new PrescriptionRepository(DbContext);
        }

        private async Task<Patient> PatientAsync(string email) =>
            await DbContext.Set<Patient>().Include(p => p.User).SingleAsync(p => p.User!.Email == email);

        // The medications table may already have the seeded medications, so reuse one with the same name
        private async Task<Medication> MedicationAsync(string name) =>
            await DbContext.Set<Medication>().FirstOrDefaultAsync(m => m.Name == name)
            ?? new Medication { Name = name, Strength = "500 mg" };

        private async Task AddPrescriptionAsync(Patient patient, string medication, DateTime startDate)
        {
            var specialist = await DbContext.Set<Specialist>().FirstAsync();
            DbContext.Set<Prescription>().Add(new Prescription
            {
                PatientId = patient.Id,
                SpecialistId = specialist.Id,
                Medication = await MedicationAsync(medication),
                Dosage = "500 mg",
                Frequency = "3x per dag",
                NumberOfDoses = 21,
                StartDate = DateOnly.FromDateTime(startDate),
                CreatedAt = startDate
            });
            await DbContext.SaveChangesAsync();
        }

        // AC-PAT-02a_1 – Nieuwste bovenaan
        [TestMethod]
        public async Task GetForPatientUser_PrescriptionsFromDifferentYears_AllShownNewestFirst()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            await AddPrescriptionAsync(jan, "Paracetamol", new DateTime(2019, 3, 1));
            await AddPrescriptionAsync(jan, "Omeprazol", new DateTime(2025, 6, 10));
            await AddPrescriptionAsync(jan, "Ibuprofen", new DateTime(2022, 11, 20));

            var result = await _sut.GetForPatientUserAsync(jan.UserId!.Value, CancellationToken.None);

            CollectionAssert.AreEqual(
                new[] { "Omeprazol", "Ibuprofen", "Paracetamol" },
                result.Select(p => p.Medication).ToArray());
        }

        // AC-PAT-02a_2 – Oude voorschrijvingen blijven zichtbaar
        [TestMethod]
        public async Task GetForPatientUser_PrescriptionOlderThanTenYears_IsStillShown()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            await AddPrescriptionAsync(jan, "Amoxicilline", DateTime.Today.AddYears(-12));

            var result = await _sut.GetForPatientUserAsync(jan.UserId!.Value, CancellationToken.None);

            Assert.IsTrue(result.Any(p => p.Medication == "Amoxicilline"));
        }

        [TestMethod]
        public async Task GetForPatientUser_ShowsTheDetailsAndWhoPrescribedIt()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            var specialist = await DbContext.Set<Specialist>().Include(s => s.User).FirstAsync();
            DbContext.Set<Prescription>().Add(new Prescription
            {
                PatientId = jan.Id,
                SpecialistId = specialist.Id,
                Medication = await MedicationAsync("Amoxicilline"),
                Dosage = "500 mg",
                Frequency = "3x per dag",
                NumberOfDoses = 21,
                StartDate = new DateOnly(2024, 2, 1),
                EndDate = new DateOnly(2024, 2, 7),
                Instructions = "Innemen met eten",
                CreatedAt = new DateTime(2024, 2, 1, 10, 0, 0)
            });
            await DbContext.SaveChangesAsync();

            var prescription = (await _sut.GetForPatientUserAsync(jan.UserId!.Value, CancellationToken.None)).Single();

            Assert.AreEqual("3x per dag", prescription.Frequency);
            Assert.AreEqual(21, prescription.NumberOfDoses);
            Assert.AreEqual(new DateOnly(2024, 2, 7), prescription.EndDate);
            Assert.AreEqual("Innemen met eten", prescription.Instructions);
            Assert.AreEqual(specialist.User.FullName, prescription.SpecialistName);
        }

        [TestMethod]
        public async Task GetForPatientUser_OtherPatientsPrescriptions_AreNotShown()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            var piet = await PatientAsync("piet.pietersen@test.nl");
            await AddPrescriptionAsync(jan, "Paracetamol", new DateTime(2024, 1, 1));
            await AddPrescriptionAsync(piet, "Metformine", new DateTime(2024, 1, 1));

            var result = await _sut.GetForPatientUserAsync(jan.UserId!.Value, CancellationToken.None);

            Assert.IsFalse(result.Any(p => p.Medication == "Metformine"));
        }
    }
}
