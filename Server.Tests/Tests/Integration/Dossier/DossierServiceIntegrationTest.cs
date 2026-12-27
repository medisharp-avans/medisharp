using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration.Dossier
{
    [TestClass]
    public class DossierServiceIntegrationTests : DatabaseTestBase
    {
        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestMethod]
        public async Task CreateResearchResultWithAttachment_StagesRealFileAndPersistsResultAndAttachment()
        {
            var tempStorageRoot = Path.Combine(Path.GetTempPath(), "medisharp-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempStorageRoot);

            try
            {
                var configuration = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Attachments:StoragePath"] = tempStorageRoot
                    })
                    .Build();

                var patientRepository = new PatientRepository(DbContext);
                var planningRepository = new PlanningRepository(DbContext);
                var sut = new DossierService(patientRepository, planningRepository, configuration);

                var patientId = await DbContext.Set<Patient>()
                    .AsNoTracking()
                    .Where(p => p.User!.Email == "piet.pietersen@test.nl")
                    .Select(p => p.Id)
                    .SingleAsync();

                var specialistUser = await DbContext.Users
                    .AsNoTracking()
                    .SingleAsync(u => u.Email == "devries@test.nl");

                var pdfBytes = "%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n"u8.ToArray();
                await using var stream = new MemoryStream(pdfBytes);
                IFormFile formFile = new FormFile(stream, 0, pdfBytes.Length, "attachments", "bloedbeeld-uitslag.pdf")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "application/pdf"
                };

                var dto = new CreateResearchResultsRequestDTO
                {
                    PatientId = patientId,
                    Status = ResearchResultStatus.Definitief,
                    Type = "Bloedonderzoek",
                    Value = "HbA1c: 41 mmol/mol",
                    Note = "Definitieve uitslag met bijlage",
                    Attachments = [formFile]
                };

                var created = await sut.CreateResearchResultWithAttachment(dto, specialistUser.Id);

                Assert.IsTrue(created.Id > 0);
                Assert.AreEqual("Bloedonderzoek", created.Type);
                Assert.AreEqual("HbA1c: 41 mmol/mol", created.Value);
                Assert.AreEqual(ResearchResultStatus.Definitief, created.Status);
                Assert.IsNotNull(created.ReleasedAt);
                Assert.HasCount(1, created.Attachments);
                Assert.AreEqual("bloedbeeld-uitslag.pdf", created.Attachments[0].FileName);
                Assert.AreEqual("application/pdf", created.Attachments[0].ContentType);
                Assert.AreEqual(pdfBytes.Length, created.Attachments[0].SizeInBytes);

                var savedAttachment = await DbContext.Set<Attachment>()
                    .AsNoTracking()
                    .SingleAsync(a => a.Id == created.Attachments[0].Id);

                Assert.AreEqual(created.Id, savedAttachment.ResearchResultId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(savedAttachment.StorageKey));

                var resolvedPath = AttachmentStorageHelper.TryResolveSafePath(configuration, savedAttachment.StorageKey);
                Assert.IsNotNull(resolvedPath);
                Assert.IsTrue(File.Exists(resolvedPath));

                var storedBytes = await File.ReadAllBytesAsync(resolvedPath);
                CollectionAssert.AreEqual(pdfBytes, storedBytes);
            }
            finally
            {
                if (Directory.Exists(tempStorageRoot))
                {
                    Directory.Delete(tempStorageRoot, recursive: true);
                }
            }
        }

        [TestMethod]
        public async Task CreateResearchResultWithAttachment_WhenDatabaseSaveFails_CleansUpStagedDirectory()
        {
            var tempStorageRoot = Path.Combine(Path.GetTempPath(), "medisharp-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempStorageRoot);

            try
            {
                var configuration = new ConfigurationBuilder()
                    .AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Attachments:StoragePath"] = tempStorageRoot
                    })
                    .Build();

                var patientRepository = new PatientRepository(DbContext);
                var planningRepository = new PlanningRepository(DbContext);
                var sut = new DossierService(patientRepository, planningRepository, configuration);

                var patientId = await DbContext.Set<Patient>()
                    .AsNoTracking()
                    .Where(p => p.User!.Email == "piet.pietersen@test.nl")
                    .Select(p => p.Id)
                    .SingleAsync();

                var specialistUser = await DbContext.Users
                    .AsNoTracking()
                    .SingleAsync(u => u.Email == "devries@test.nl");

                var pdfBytes = "%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n"u8.ToArray();
                await using var stream = new MemoryStream(pdfBytes);
                IFormFile formFile = new FormFile(stream, 0, pdfBytes.Length, "attachments", "bloedbeeld-uitslag.pdf")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "application/pdf"
                };

                // Overtreed de kolomlimiet van Type (max 50 tekens in ResearchResultConfiguration) om een DbUpdateException af te dwingen
                var dto = new CreateResearchResultsRequestDTO
                {
                    PatientId = patientId,
                    Status = ResearchResultStatus.Concept,
                    Type = new string('A', 51),
                    Value = "Testwaarde",
                    Attachments = [formFile]
                };

                await Assert.ThrowsAsync<DbUpdateException>(
                    () => sut.CreateResearchResultWithAttachment(dto, specialistUser.Id));

                Assert.IsEmpty(Directory.EnumerateFileSystemEntries(tempStorageRoot));
            }
            finally
            {
                if (Directory.Exists(tempStorageRoot))
                {
                    Directory.Delete(tempStorageRoot, recursive: true);
                }
            }
        }
    }
}