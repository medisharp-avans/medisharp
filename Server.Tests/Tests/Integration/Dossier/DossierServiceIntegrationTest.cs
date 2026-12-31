using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Server.Tests.TestDb.DataInitializers;

namespace Server.Tests.Tests.Integration.Dossier
{
    [TestClass]
    public class DossierServiceIntegrationTests : DatabaseTestBase
    {
        private static readonly byte[] ValidPdfBytes =
            "%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\ntrailer\n<< /Root 1 0 R >>\n%%EOF\n"u8.ToArray();

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        private static IFormFile CreatePdfFormFile(string fileName)
        {
            var stream = new MemoryStream(ValidPdfBytes);
            return new FormFile(stream, 0, ValidPdfBytes.Length, "attachments", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/pdf"
            };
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

                var researchResultRepository = new ResearchResultRepository(DbContext);
                var patientRepository = new PatientRepository(DbContext);
                var planningRepository = new PlanningRepository(DbContext);
                var sut = new DossierService(researchResultRepository, patientRepository, planningRepository, configuration);

                var patientId = await DbContext.Set<Patient>()
                    .AsNoTracking()
                    .Where(p => p.User!.Email == "piet.pietersen@test.nl")
                    .Select(p => p.Id)
                    .SingleAsync();

                var specialistUser = await DbContext.Users
                    .AsNoTracking()
                    .SingleAsync(u => u.Email == "devries@test.nl");

                var dto = new CreateResearchResultsRequestDTO
                {
                    PatientId = patientId,
                    Status = ResearchResultStatus.Definitief,
                    Type = "Bloedonderzoek",
                    Value = "HbA1c: 41 mmol/mol",
                    Note = "Definitieve uitslag met bijlage",
                    Attachments = [CreatePdfFormFile("bloedbeeld-uitslag.pdf")]
                };

                var created = await sut.CreateResearchResultWithAttachmentsAsync(dto, specialistUser.Id);

                Assert.IsTrue(created.Id > 0);
                Assert.AreEqual("Bloedonderzoek", created.Type);
                Assert.AreEqual("HbA1c: 41 mmol/mol", created.Value);
                Assert.AreEqual(ResearchResultStatus.Definitief, created.Status);
                Assert.IsNotNull(created.ReleasedAt);
                Assert.HasCount(1, created.Attachments);
                Assert.AreEqual("bloedbeeld-uitslag.pdf", created.Attachments[0].FileName);
                Assert.AreEqual("application/pdf", created.Attachments[0].ContentType);
                Assert.AreEqual(ValidPdfBytes.Length, created.Attachments[0].SizeInBytes);

                var savedAttachment = await DbContext.Set<Attachment>()
                    .AsNoTracking()
                    .SingleAsync(a => a.Id == created.Attachments[0].Id);

                Assert.AreEqual(created.Id, savedAttachment.ResearchResultId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(savedAttachment.StorageKey));

                var resolvedPath = AttachmentStorageHelper.TryResolveSafePath(configuration, savedAttachment.StorageKey);
                Assert.IsNotNull(resolvedPath);
                Assert.IsTrue(File.Exists(resolvedPath));

                var storedBytes = await File.ReadAllBytesAsync(resolvedPath);
                CollectionAssert.AreEqual(ValidPdfBytes, storedBytes);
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

                var researchResultRepository = new ResearchResultRepository(DbContext);
                var patientRepository = new PatientRepository(DbContext);
                var planningRepository = new PlanningRepository(DbContext);
                var sut = new DossierService(researchResultRepository, patientRepository, planningRepository, configuration);

                var patientId = await DbContext.Set<Patient>()
                    .AsNoTracking()
                    .Where(p => p.User!.Email == "piet.pietersen@test.nl")
                    .Select(p => p.Id)
                    .SingleAsync();

                var specialistUser = await DbContext.Users
                    .AsNoTracking()
                    .SingleAsync(u => u.Email == "devries@test.nl");

                // Overtreed de kolomlimiet van Type (max 50 tekens in ResearchResultConfiguration) om een DbUpdateException af te dwingen
                var dto = new CreateResearchResultsRequestDTO
                {
                    PatientId = patientId,
                    Status = ResearchResultStatus.Concept,
                    Type = new string('A', 51),
                    Value = "Testwaarde",
                    Attachments = [CreatePdfFormFile("bloedbeeld-uitslag.pdf")]
                };

                await Assert.ThrowsAsync<DbUpdateException>(
                    () => sut.CreateResearchResultWithAttachmentsAsync(dto, specialistUser.Id));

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

        [TestMethod]
        public async Task UpdateResearchResultWithAttachments_DraftFlow_AddsAndRemovesFilesAndFinalizes()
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

                var researchResultRepository = new ResearchResultRepository(DbContext);
                var patientRepository = new PatientRepository(DbContext);
                var planningRepository = new PlanningRepository(DbContext);
                var sut = new DossierService(researchResultRepository, patientRepository, planningRepository, configuration);

                var patientId = await DbContext.Set<Patient>()
                    .AsNoTracking()
                    .Where(p => p.User!.Email == "piet.pietersen@test.nl")
                    .Select(p => p.Id)
                    .SingleAsync();

                var specialistUser = await DbContext.Users
                    .AsNoTracking()
                    .SingleAsync(u => u.Email == "devries@test.nl");

                TestLog.Step($"Creating draft ResearchResult for patient {patientId} by user {specialistUser.Id}");
                var created = await sut.CreateResearchResultWithAttachmentsAsync(
                    new CreateResearchResultsRequestDTO
                    {
                        PatientId = patientId,
                        Status = ResearchResultStatus.Concept,
                        Type = "Bloedonderzoek",
                        Value = "Conceptwaarde",
                        Note = "Eerste concept",
                        Attachments = [CreatePdfFormFile("eerste-bijlage.pdf")]
                    },
                    specialistUser.Id);

                TestLog.Step($"Created ResearchResult Id={created.Id}, AttachmentId={created.Attachments[0].Id}");

                var initialAttachment = await DbContext.Set<Attachment>()
                    .AsNoTracking()
                    .SingleAsync(a => a.Id == created.Attachments[0].Id);

                var initialFilePath = AttachmentStorageHelper.TryResolveSafePath(configuration, initialAttachment.StorageKey);
                Assert.IsNotNull(initialFilePath);
                Assert.IsTrue(File.Exists(initialFilePath));

                TestLog.Step($"Before Update: tracked entries count={DbContext.ChangeTracker.Entries().Count()}");
                TestLog.Step(DbContext.ChangeTracker.DebugView.ShortView);

                try
                {
                    var updated = await sut.UpdateResearchResultWithAttachmentsAsync(
                        created.Id,
                        new UpdateResearchResultRequestDTO
                        {
                            Status = ResearchResultStatus.Definitief,
                            Value = "Definitieve waarde",
                            RemoveAttachmentIds = [initialAttachment.Id],
                            NewAttachments = [CreatePdfFormFile("tweede-bijlage.pdf")]
                        },
                        specialistUser.Id);

                    TestLog.Step($"Updated ResearchResult Id={updated.Id}, Status={updated.Status}, Attachments={updated.Attachments.Count}");

                    var dbResult = await DbContext.Set<ResearchResult>()
                        .AsNoTracking()
                        .SingleAsync(r => r.Id == created.Id);

                    Assert.AreEqual(ResearchResultStatus.Definitief, dbResult.Status);
                    Assert.AreEqual(ResearchResultStatus.Definitief, updated.Status);
                    Assert.AreEqual("Definitieve waarde", updated.Value);
                    Assert.AreEqual("Eerste concept", updated.Note);
                    Assert.IsNotNull(updated.ReleasedAt);
                    Assert.HasCount(1, updated.Attachments);
                    Assert.AreEqual("tweede-bijlage.pdf", updated.Attachments[0].FileName);

                    // Verwijderd bestand moet op schijf zijn opgeruimd
                    Assert.IsFalse(File.Exists(initialFilePath));

                    var newAttachment = await DbContext.Set<Attachment>()
                        .AsNoTracking()
                        .SingleAsync(a => a.Id == updated.Attachments[0].Id);

                    var newFilePath = AttachmentStorageHelper.TryResolveSafePath(configuration, newAttachment.StorageKey);
                    Assert.IsNotNull(newFilePath);
                    Assert.IsTrue(File.Exists(newFilePath));

                    // Een definitief resultaat mag niet meer aangepast worden
                    await Assert.ThrowsAsync<InvalidOperationException>(
                        () => sut.UpdateResearchResultWithAttachmentsAsync(
                            created.Id,
                            new UpdateResearchResultRequestDTO { Note = "Niet meer toegestaan" },
                            specialistUser.Id));
                }
                catch (Exception ex)
                {
                    TestLog.Step($"Update failed with {ex.GetType().Name}: {ex.Message}");
                    TestLog.Step($"ChangeTracker LongView after failure:{Environment.NewLine}{DbContext.ChangeTracker.DebugView.LongView}");
                    throw;
                }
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
        public async Task DeleteResearchResultAsync_DraftWithAttachment_DeletesFromDbAndRemovesFileFromDisk()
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

                var researchResultRepository = new ResearchResultRepository(DbContext);
                var patientRepository = new PatientRepository(DbContext);
                var planningRepository = new PlanningRepository(DbContext);
                var sut = new DossierService(researchResultRepository, patientRepository, planningRepository, configuration);

                var patientId = await DbContext.Set<Patient>()
                    .AsNoTracking()
                    .Where(p => p.User!.Email == "piet.pietersen@test.nl")
                    .Select(p => p.Id)
                    .SingleAsync();

                var specialistUser = await DbContext.Users
                    .AsNoTracking()
                    .SingleAsync(u => u.Email == "devries@test.nl");

                var created = await sut.CreateResearchResultWithAttachmentsAsync(
                    new CreateResearchResultsRequestDTO
                    {
                        PatientId = patientId,
                        Status = ResearchResultStatus.Concept,
                        Type = "Bloedonderzoek",
                        Value = "Conceptwaarde",
                        Note = "Concept dat verwijderd wordt",
                        Attachments = [CreatePdfFormFile("te-verwijderen.pdf")]
                    },
                    specialistUser.Id);

                var attachment = await DbContext.Set<Attachment>()
                    .AsNoTracking()
                    .SingleAsync(a => a.Id == created.Attachments[0].Id);

                var filePath = AttachmentStorageHelper.TryResolveSafePath(configuration, attachment.StorageKey);
                Assert.IsNotNull(filePath);
                Assert.IsTrue(File.Exists(filePath));

                await sut.DeleteResearchResultAsync(created.Id, specialistUser.Id);

                var resultExists = await DbContext.Set<ResearchResult>()
                    .AsNoTracking()
                    .AnyAsync(r => r.Id == created.Id);

                var attachmentExists = await DbContext.Set<Attachment>()
                    .AsNoTracking()
                    .AnyAsync(a => a.Id == attachment.Id);

                Assert.IsFalse(resultExists);
                Assert.IsFalse(attachmentExists);
                Assert.IsFalse(File.Exists(filePath));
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