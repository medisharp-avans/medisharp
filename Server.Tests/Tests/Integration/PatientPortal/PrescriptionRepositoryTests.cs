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

        private async Task AddPrescriptionAsync(Patient patient, string medication, DateTime startDate, DateOnly? endDate = null)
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
                EndDate = endDate,
                CreatedAt = startDate
            });
            await DbContext.SaveChangesAsync();
        }

        private Task<PagedResult<PrescriptionDTO>> PageAsync(Patient patient, PagedQuery? query = null,
            PrescriptionStatus? status = null) =>
            _sut.GetPageForPatientUserAsync(patient.UserId!.Value, query ?? new PagedQuery(), status, CancellationToken.None);

        // AC-PAT-02a_1 – Nieuwste bovenaan
        [TestMethod]
        public async Task GetPage_PrescriptionsFromDifferentYears_NewestFirst()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            await AddPrescriptionAsync(jan, "Paracetamol", new DateTime(2019, 3, 1));
            await AddPrescriptionAsync(jan, "Omeprazol", new DateTime(2025, 6, 10));
            await AddPrescriptionAsync(jan, "Ibuprofen", new DateTime(2022, 11, 20));

            var result = await PageAsync(jan);

            CollectionAssert.AreEqual(
                new[] { "Omeprazol", "Ibuprofen", "Paracetamol" },
                result.Items.Select(p => p.Medication).ToArray());
        }

        // AC-PAT-02a_2 – Oude voorschrijvingen blijven zichtbaar
        [TestMethod]
        public async Task GetPage_PrescriptionOlderThanTenYears_IsStillShown()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            await AddPrescriptionAsync(jan, "Amoxicilline", DateTime.Today.AddYears(-12));

            var result = await PageAsync(jan);

            Assert.IsTrue(result.Items.Any(p => p.Medication == "Amoxicilline"));
        }

        [TestMethod]
        public async Task GetPage_ShowsTheDetailsAndWhoPrescribedIt()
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

            var prescription = (await PageAsync(jan)).Items.Single();

            Assert.AreEqual("3x per dag", prescription.Frequency);
            Assert.AreEqual(21, prescription.NumberOfDoses);
            Assert.AreEqual(new DateOnly(2024, 2, 7), prescription.EndDate);
            Assert.AreEqual("Innemen met eten", prescription.Instructions);
            Assert.AreEqual(specialist.User.FullName, prescription.SpecialistName);
        }

        [TestMethod]
        public async Task GetPage_OtherPatientsPrescriptions_AreNotShown()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            var piet = await PatientAsync("piet.pietersen@test.nl");
            await AddPrescriptionAsync(jan, "Paracetamol", new DateTime(2024, 1, 1));
            await AddPrescriptionAsync(piet, "Metformine", new DateTime(2024, 1, 1));

            var result = await PageAsync(jan);

            Assert.IsFalse(result.Items.Any(p => p.Medication == "Metformine"));
            Assert.AreEqual(1, result.TotalCount);
        }

        [TestMethod]
        public async Task GetPage_SecondPage_ReturnsTheNextOnesAndTheTotal()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            for (var month = 1; month <= 12; month++)
                await AddPrescriptionAsync(jan, "Paracetamol", new DateTime(2024, month, 1));

            var result = await PageAsync(jan, new PagedQuery { Page = 2, PageSize = 5 });

            Assert.AreEqual(12, result.TotalCount);
            Assert.AreEqual(3, result.TotalPages);
            CollectionAssert.AreEqual(
                new[] { 7, 6, 5, 4, 3 },
                result.Items.Select(p => p.StartDate.Month).ToArray());
        }

        [TestMethod]
        public async Task GetPage_SearchOnMedication_OnlyShowsMatches()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            await AddPrescriptionAsync(jan, "Paracetamol", new DateTime(2024, 1, 1));
            await AddPrescriptionAsync(jan, "Ibuprofen", new DateTime(2024, 2, 1));

            var result = await PageAsync(jan, new PagedQuery { Search = "ibu" });

            CollectionAssert.AreEqual(new[] { "Ibuprofen" }, result.Items.Select(p => p.Medication).ToArray());
            Assert.AreEqual(1, result.TotalCount);
        }

        [TestMethod]
        public async Task GetPage_SortOnMedication_Alphabetical()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            await AddPrescriptionAsync(jan, "Paracetamol", new DateTime(2024, 1, 1));
            await AddPrescriptionAsync(jan, "Ibuprofen", new DateTime(2023, 1, 1));
            await AddPrescriptionAsync(jan, "Omeprazol", new DateTime(2025, 1, 1));

            var result = await PageAsync(jan, new PagedQuery { SortBy = "medication" });

            CollectionAssert.AreEqual(
                new[] { "Ibuprofen", "Omeprazol", "Paracetamol" },
                result.Items.Select(p => p.Medication).ToArray());
        }

        [TestMethod]
        public async Task GetPage_SortOnMedication_RunningOnesFirst()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            var today = DateOnly.FromDateTime(DateTime.Today);
            await AddPrescriptionAsync(jan, "Amoxicilline", DateTime.Today.AddDays(-20), today.AddDays(-1));
            await AddPrescriptionAsync(jan, "Paracetamol", DateTime.Today.AddDays(-20));
            await AddPrescriptionAsync(jan, "Omeprazol", DateTime.Today.AddDays(-20), today);

            var result = await PageAsync(jan, new PagedQuery { SortBy = "medication" });

            CollectionAssert.AreEqual(
                new[] { "Omeprazol", "Paracetamol", "Amoxicilline" },
                result.Items.Select(p => p.Medication).ToArray());
        }

        [TestMethod]
        public async Task GetPage_DefaultSort_RunningOnesFirstThenNewestFirst()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            var today = DateOnly.FromDateTime(DateTime.Today);
            await AddPrescriptionAsync(jan, "Amoxicilline", DateTime.Today.AddDays(-5), today.AddDays(-1));
            await AddPrescriptionAsync(jan, "Paracetamol", DateTime.Today.AddDays(-40));
            await AddPrescriptionAsync(jan, "Omeprazol", DateTime.Today.AddDays(-10), today);

            var result = await PageAsync(jan);

            CollectionAssert.AreEqual(
                new[] { "Omeprazol", "Paracetamol", "Amoxicilline" },
                result.Items.Select(p => p.Medication).ToArray());
        }

        [TestMethod]
        public async Task GetPage_StatusFilter_OnlyShowsRunningOrOnlyEnded()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            var today = DateOnly.FromDateTime(DateTime.Today);
            await AddPrescriptionAsync(jan, "Amoxicilline", DateTime.Today.AddDays(-20), today.AddDays(-1));
            await AddPrescriptionAsync(jan, "Paracetamol", DateTime.Today.AddDays(-20));
            await AddPrescriptionAsync(jan, "Omeprazol", DateTime.Today.AddDays(-20), today);

            var running = await PageAsync(jan, status: PrescriptionStatus.Running);
            var ended = await PageAsync(jan, status: PrescriptionStatus.Ended);

            CollectionAssert.AreEquivalent(new[] { "Paracetamol", "Omeprazol" }, running.Items.Select(p => p.Medication).ToArray());
            Assert.AreEqual(2, running.TotalCount);
            CollectionAssert.AreEqual(new[] { "Amoxicilline" }, ended.Items.Select(p => p.Medication).ToArray());
        }

        [TestMethod]
        public async Task GetPage_SortOnStatus_DescendingShowsEndedFirst()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            var today = DateOnly.FromDateTime(DateTime.Today);
            await AddPrescriptionAsync(jan, "Amoxicilline", DateTime.Today.AddDays(-20), today.AddDays(-1));
            await AddPrescriptionAsync(jan, "Paracetamol", DateTime.Today.AddDays(-20));

            var ascending = await PageAsync(jan, new PagedQuery { SortBy = "status" });
            var descending = await PageAsync(jan, new PagedQuery { SortBy = "status", SortDescending = true });

            CollectionAssert.AreEqual(new[] { "Paracetamol", "Amoxicilline" }, ascending.Items.Select(p => p.Medication).ToArray());
            CollectionAssert.AreEqual(new[] { "Amoxicilline", "Paracetamol" }, descending.Items.Select(p => p.Medication).ToArray());
        }

        [TestMethod]
        public async Task GetPage_SortOnNumberOfDoses_Ascending()
        {
            var jan = await PatientAsync("jan.jansen@test.nl");
            await AddPrescriptionAsync(jan, "Paracetamol", new DateTime(2024, 1, 1)); // 21 doses
            var specialist = await DbContext.Set<Specialist>().FirstAsync();
            DbContext.Set<Prescription>().Add(new Prescription
            {
                PatientId = jan.Id,
                SpecialistId = specialist.Id,
                Medication = await MedicationAsync("Ibuprofen"),
                Frequency = "1x per dag",
                NumberOfDoses = 7,
                StartDate = new DateOnly(2024, 2, 1)
            });
            await DbContext.SaveChangesAsync();

            var result = await PageAsync(jan, new PagedQuery { SortBy = "numberofdoses" });

            CollectionAssert.AreEqual(new[] { "Ibuprofen", "Paracetamol" }, result.Items.Select(p => p.Medication).ToArray());
        }
    }
}
