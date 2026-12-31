using Microsoft.EntityFrameworkCore;
using Server.Models;
using Server.Models.DTO.Common;
using Server.Models.Enums;
using Server.Repositories.PatientPortal;
using Server.Tests.TestDb;
using Server.Tests.TestDb.DataInitializers;
using Server.Utils;

namespace Server.Tests.Tests.Integration.Dossier
{
    [TestClass]
    public class ResearchResultRepositoryTests : DatabaseTestBase
    {
        private ResearchResultRepository _sut = null!;

        protected override Func<DbContext, Task>? GetTestDataInitializer()
        {
            return new BaseTestDataInitializer().SeedAsync;
        }

        [TestInitialize]
        public void CreateSut()
        {
            _sut = new ResearchResultRepository(DbContext);
        }

        private async Task<int> GetPatientIdByEmailAsync(string email)
        {
            return await DbContext.Set<Patient>()
                .AsNoTracking()
                .Where(p => p.User!.Email == email)
                .Select(p => p.Id)
                .SingleAsync();
        }

        private async Task<int> GetUserIdByEmailAsync(string email)
        {
            return await DbContext.Users
                .AsNoTracking()
                .Where(u => u.Email == email)
                .Select(u => u.Id)
                .SingleAsync();
        }

        private async Task<GeneralPractitioner> AssignGeneralPractitionerAsync(int patientId, int gpUserId)
        {
            var gp = await DbContext.Set<GeneralPractitioner>()
                .FirstOrDefaultAsync(g => g.UserId == gpUserId);

            if (gp == null)
            {
                gp = new GeneralPractitioner { UserId = gpUserId };
                DbContext.Set<GeneralPractitioner>().Add(gp);
                await DbContext.SaveChangesAsync();
            }

            var patient = await DbContext.Set<Patient>().SingleAsync(p => p.Id == patientId);
            patient.GeneralPractitionerId = gp.Id;
            await DbContext.SaveChangesAsync();

            return gp;
        }

        private async Task<ResearchResult> AddResearchResultAsync(
            int patientId,
            int enteredById,
            DateTime releasedAt,
            string type = "Bloedonderzoek",
            string value = "HbA1c: 42 mmol/mol",
            string note = "Controleuitslag",
            ResearchResultStatus status = ResearchResultStatus.Definitief,
            ICollection<Attachment>? attachments = null)
        {
            var entity = new ResearchResult
            {
                PatientId = patientId,
                EnteredById = enteredById,
                ReleasedAt = releasedAt,
                Type = type,
                Value = value,
                Note = note,
                Status = status,
                Attachments = attachments ?? []
            };

            DbContext.Set<ResearchResult>().Add(entity);
            await DbContext.SaveChangesAsync();
            return entity;
        }

        [TestMethod]
        public async Task GetResearchResultsPagedForPatientAsync_DefaultQuery_OrdersByMostRecentAndRespectsRequestedPageSize()
        {
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var enteredById = await GetUserIdByEmailAsync("devries@test.nl");
            var baseTime = new DateTime(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);

            for (var i = 0; i < 12; i++)
            {
                await AddResearchResultAsync(
                    patientId: patientId,
                    enteredById: enteredById,
                    releasedAt: baseTime.AddHours(i),
                    type: $"Onderzoek {i + 1}",
                    value: $"Waarde {i + 1}");
            }

            var page1 = await _sut.GetResearchResultsPagedForPatientAsync(
                patientId,
                new PagedQuery
                {
                    Page = 1,
                    PageSize = 50,
                    SortBy = "released_at",
                    SortDescending = true
                },
                status: null);

            Assert.AreEqual(12, page1.TotalCount);
            Assert.AreEqual(1, page1.Page);
            Assert.AreEqual(50, page1.PageSize);
            Assert.HasCount(12, page1.Items);

            Assert.AreEqual("Onderzoek 12", page1.Items[0].Type);
            Assert.AreEqual("Onderzoek 3", page1.Items[9].Type);

            var page2 = await _sut.GetResearchResultsPagedForPatientAsync(
                patientId,
                new PagedQuery
                {
                    Page = 2,
                    PageSize = 10,
                    SortBy = "released_at",
                    SortDescending = true
                },
                status: null);

            Assert.AreEqual(2, page2.Page);
            Assert.HasCount(2, page2.Items);
            Assert.AreEqual("Onderzoek 2", page2.Items[0].Type);
            Assert.AreEqual("Onderzoek 1", page2.Items[1].Type);
        }

        [TestMethod]
        public async Task GetResearchResultsPagedForPatientAsync_OnlyReturnsResultsForRequestedPatient()
        {
            var targetPatientId = await GetPatientIdByEmailAsync("jan.jansen@test.nl");
            var otherPatientId = await GetPatientIdByEmailAsync("anna.deboer@test.nl");
            var enteredById = await GetUserIdByEmailAsync("bakker@test.nl");

            var targetResult = await AddResearchResultAsync(
                patientId: targetPatientId,
                enteredById: enteredById,
                releasedAt: new DateTime(2026, 12, 5, 10, 0, 0, DateTimeKind.Utc),
                type: "Bloedbeeld Jan Jansen");

            await AddResearchResultAsync(
                patientId: otherPatientId,
                enteredById: enteredById,
                releasedAt: new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc),
                type: "Onderzoek Anna de Boer");

            var result = await _sut.GetResearchResultsPagedForPatientAsync(targetPatientId, new PagedQuery(), status: null);

            Assert.IsTrue(result.Items.Any(r => r.Id == targetResult.Id));
            Assert.IsFalse(result.Items.Any(r => r.Type == "Onderzoek Anna de Boer"));
        }

        [TestMethod]
        public async Task GetResearchResultsPagedForPatientAsync_WithSearchAndStatusFilter_FiltersMatchingResults()
        {
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var enteredById = await GetUserIdByEmailAsync("devries@test.nl");

            await AddResearchResultAsync(
                patientId: patientId,
                enteredById: enteredById,
                releasedAt: new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc),
                type: "Bloedonderzoek",
                value: "HbA1c: 42 mmol/mol",
                note: "Stabiele waarde",
                status: ResearchResultStatus.Definitief);

            await AddResearchResultAsync(
                patientId: patientId,
                enteredById: enteredById,
                releasedAt: new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc),
                type: "Bloedonderzoek concept",
                value: "HbA1c: 48 mmol/mol",
                note: "Nog in concept",
                status: ResearchResultStatus.Concept);

            await AddResearchResultAsync(
                patientId: patientId,
                enteredById: enteredById,
                releasedAt: new DateTime(2026, 12, 4, 9, 0, 0, DateTimeKind.Utc),
                type: "Röntgenfoto thorax",
                value: "Geen afwijkingen",
                note: "Normaal thoraxbeeld",
                status: ResearchResultStatus.Definitief);

            var searchResult = await _sut.GetResearchResultsPagedForPatientAsync(
                patientId,
                new PagedQuery { Search = "HbA1c" },
                status: null);

            Assert.AreEqual(1, searchResult.TotalCount);

            var filteredResult = await _sut.GetResearchResultsPagedForPatientAsync(
                patientId,
                new PagedQuery { Search = "HbA1c" },
                ResearchResultStatus.Definitief);

            Assert.AreEqual(1, filteredResult.TotalCount);
            Assert.HasCount(1, filteredResult.Items);
            Assert.AreEqual("Bloedonderzoek", filteredResult.Items[0].Type);
            Assert.AreEqual(ResearchResultStatus.Definitief, filteredResult.Items[0].Status);
        }

        [TestMethod]
        public async Task GetResearchResultsPagedForPatientAsync_MapsEnteredByNameAndAttachments()
        {
            var patientId = await GetPatientIdByEmailAsync("anna.deboer@test.nl");
            var enteredById = await GetUserIdByEmailAsync("smit@test.nl");
            var uploadedAt = new DateTime(2026, 12, 4, 11, 30, 0, DateTimeKind.Utc);

            var created = await AddResearchResultAsync(
                patientId: patientId,
                enteredById: enteredById,
                releasedAt: new DateTime(2026, 12, 4, 11, 0, 0, DateTimeKind.Utc),
                type: "CT-scan",
                value: "Afgerond",
                note: "Verslag bijgevoegd",
                status: ResearchResultStatus.Definitief,
                attachments:
                [
                    new Attachment
                    {
                        FileName = "ct-verslag.pdf",
                        ContentType = "application/pdf",
                        StorageKey = "secret-blob-key-123",
                        SizeInBytes = 102400,
                        UploadedAt = uploadedAt,
                        UploadedById = enteredById
                    }
                ]);

            var result = await _sut.GetResearchResultsPagedForPatientAsync(
                patientId,
                new PagedQuery { Search = "CT-scan" },
                status: null);

            var item = result.Items.Single(r => r.Id == created.Id);
            Assert.Contains("Smit", item.EnteredByName);
            Assert.HasCount(1, item.Attachments);
            Assert.AreEqual("ct-verslag.pdf", item.Attachments[0].FileName);
            Assert.AreEqual("application/pdf", item.Attachments[0].ContentType);
            Assert.AreEqual(102400, item.Attachments[0].SizeInBytes);
            Assert.AreEqual(ConvertDateTimeTo.DutchTime(uploadedAt), item.Attachments[0].UploadedAt);
        }

        [TestMethod]
        public async Task GetResearchResultsPagedForGeneralPractitionerAsync_OnlyReturnsResultsForAssignedPatients()
        {
            var gp1UserId = await GetUserIdByEmailAsync("devries@test.nl");
            var gp2UserId = await GetUserIdByEmailAsync("bakker@test.nl");
            var assignedPatientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var otherPatientId = await GetPatientIdByEmailAsync("jan.jansen@test.nl");

            var gp1 = await AssignGeneralPractitionerAsync(assignedPatientId, gp1UserId);
            await AssignGeneralPractitionerAsync(otherPatientId, gp2UserId);

            var ownPatientResult = await AddResearchResultAsync(
                patientId: assignedPatientId,
                enteredById: gp1UserId,
                releasedAt: new DateTime(2026, 12, 7, 9, 0, 0, DateTimeKind.Utc),
                type: "Uitslag eigen patiënt");

            await AddResearchResultAsync(
                patientId: otherPatientId,
                enteredById: gp2UserId,
                releasedAt: new DateTime(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc),
                type: "Uitslag andere huisarts");

            var result = await _sut.GetResearchResultsPagedForGeneralPractitionerAsync(
                gp1.Id,
                new PagedQuery(),
                status: null);

            Assert.IsTrue(result.Items.Any(r => r.Id == ownPatientResult.Id));
            Assert.IsFalse(result.Items.Any(r => r.Type == "Uitslag andere huisarts"));
        }

        [TestMethod]
        public async Task GetResearchResultsPagedForGeneralPractitionerAsync_IncludesPatientInfo_AndSearchesByNameBsnAndEmail()
        {
            var gpUserId = await GetUserIdByEmailAsync("devries@test.nl");
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var gp = await AssignGeneralPractitionerAsync(patientId, gpUserId);

            var patient = await DbContext.Set<Patient>()
                .Include(p => p.User)
                .SingleAsync(p => p.Id == patientId);

            await AddResearchResultAsync(
                patientId: patientId,
                enteredById: gpUserId,
                releasedAt: new DateTime(2026, 12, 8, 9, 0, 0, DateTimeKind.Utc),
                type: "Bloedbeeld");

            if (!string.IsNullOrWhiteSpace(patient.Bsn))
            {
                var byBsn = await _sut.GetResearchResultsPagedForGeneralPractitionerAsync(
                    gp.Id,
                    new PagedQuery { Search = patient.Bsn },
                    status: null);

                Assert.IsTrue(byBsn.Items.Any(i => i.Patient != null && i.Patient.Id == patientId));
                var match = byBsn.Items.First(i => i.Patient?.Id == patientId);
                Assert.AreEqual(patient.Bsn, match.Patient!.Bsn);
                Assert.AreEqual(patient.User?.Email, match.Patient.Email);
                Assert.IsFalse(string.IsNullOrWhiteSpace(match.Patient.Name));
            }

            if (!string.IsNullOrWhiteSpace(patient.User?.Email))
            {
                var byEmail = await _sut.GetResearchResultsPagedForGeneralPractitionerAsync(
                    gp.Id,
                    new PagedQuery { Search = patient.User.Email },
                    status: null);

                Assert.IsTrue(byEmail.Items.Any(i => i.Patient != null && i.Patient.Id == patientId));
            }
        }

        [TestMethod]
        public async Task GetResearchResultsPagedForPatientAsync_DoesNotIncludePatientInfo()
        {
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var enteredById = await GetUserIdByEmailAsync("devries@test.nl");

            await AddResearchResultAsync(
                patientId: patientId,
                enteredById: enteredById,
                releasedAt: new DateTime(2026, 12, 8, 10, 0, 0, DateTimeKind.Utc),
                type: "Controle");

            var result = await _sut.GetResearchResultsPagedForPatientAsync(patientId, new PagedQuery(), status: null);

            Assert.IsTrue(result.Items.Count > 0);
            Assert.IsTrue(result.Items.All(i => i.Patient == null));
        }

        [TestMethod]
        public async Task GetResearchResultsPagedForPatientAsync_SearchWithLikeWildcards_MatchesLiterally()
        {
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var enteredById = await GetUserIdByEmailAsync("devries@test.nl");

            await AddResearchResultAsync(patientId, enteredById, new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc),
                type: "Bloedonderzoek", value: "Saturatie 98%", note: "Normaal");
            await AddResearchResultAsync(patientId, enteredById, new DateTime(2026, 12, 3, 9, 0, 0, DateTimeKind.Utc),
                type: "ECG", value: "72 bpm", note: "Normaal");

            var percentSearch = await _sut.GetResearchResultsPagedForPatientAsync(
                patientId, new PagedQuery { Search = "%" }, status: null);
            var underscoreSearch = await _sut.GetResearchResultsPagedForPatientAsync(
                patientId, new PagedQuery { Search = "_" }, status: null);

            Assert.AreEqual(1, percentSearch.TotalCount);
            Assert.AreEqual(0, underscoreSearch.TotalCount);
        }

        [TestMethod]
        public async Task GetResearchResultByIdForSpecialistAsync_OtherSpecialist_ReturnsNull()
        {
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var ownerId = await GetUserIdByEmailAsync("devries@test.nl");
            var otherId = await GetUserIdByEmailAsync("bakker@test.nl");

            var entity = await AddResearchResultAsync(patientId, ownerId,
                new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc), status: ResearchResultStatus.Concept);

            var own = await _sut.GetResearchResultByIdForSpecialistAsync(entity.Id, ownerId);
            var other = await _sut.GetResearchResultByIdForSpecialistAsync(entity.Id, otherId);

            Assert.IsNotNull(own);
            Assert.IsNull(other);
        }

        [TestMethod]
        public async Task AddResearchResultAsync_PersistsResultAndAttachments_ReturnsOverviewDto()
        {
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var specialistUserId = await GetUserIdByEmailAsync("devries@test.nl");
            var uploadedAt = new DateTime(2026, 12, 10, 14, 0, 0, DateTimeKind.Utc);

            var entity = new ResearchResult
            {
                PatientId = patientId,
                EnteredById = specialistUserId,
                Status = ResearchResultStatus.Definitief,
                Type = "ECG",
                Value = "Sinusritme",
                Note = "Geen afwijkingen",
                ReleasedAt = uploadedAt,
                Attachments =
                [
                    new Attachment
                    {
                        FileName = "ecg.pdf",
                        ContentType = "application/pdf",
                        StorageKey = "dir/filekey",
                        SizeInBytes = 2048,
                        UploadedAt = uploadedAt,
                        UploadedById = specialistUserId
                    }
                ]
            };

            var created = await _sut.AddResearchResultAsync(entity);

            Assert.IsTrue(created.Id > 0);
            Assert.AreEqual("ECG", created.Type);
            Assert.AreEqual(ResearchResultStatus.Definitief, created.Status);
            Assert.HasCount(1, created.Attachments);
            Assert.AreEqual("ecg.pdf", created.Attachments[0].FileName);
        }

        [TestMethod]
        public async Task UpdateResearchResultAsync_UpdatesFieldsAddsAndRemovesAttachments()
        {
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var specialistUserId = await GetUserIdByEmailAsync("devries@test.nl");
            var uploadedAt = new DateTime(2026, 12, 10, 14, 0, 0, DateTimeKind.Utc);

            var oldAttachment = new Attachment
            {
                FileName = "oud.pdf",
                ContentType = "application/pdf",
                StorageKey = "dir/oldkey",
                SizeInBytes = 1024,
                UploadedAt = uploadedAt,
                UploadedById = specialistUserId
            };

            var created = await AddResearchResultAsync(
                patientId: patientId,
                enteredById: specialistUserId,
                releasedAt: uploadedAt,
                type: "Bloedonderzoek",
                value: "Oud",
                note: "Conceptnotitie",
                status: ResearchResultStatus.Concept,
                attachments: [oldAttachment]);

            var tracked = await _sut.GetResearchResultForUpdateAsync(created.Id);
            Assert.IsNotNull(tracked);

            tracked.Value = "Nieuw";
            tracked.Note = "Bijgewerkt";
            tracked.Status = ResearchResultStatus.Definitief;
            tracked.Attachments.Add(new Attachment
            {
                FileName = "nieuw.pdf",
                ContentType = "application/pdf",
                StorageKey = "dir/newkey",
                SizeInBytes = 2048,
                UploadedAt = uploadedAt.AddMinutes(5),
                UploadedById = specialistUserId
            });

            var updated = await _sut.UpdateResearchResultAsync(tracked, [oldAttachment]);

            var removedExists = await DbContext.Set<Attachment>()
                .AsNoTracking()
                .AnyAsync(a => a.Id == oldAttachment.Id);

            Assert.IsFalse(removedExists);

            Assert.AreEqual("Nieuw", updated.Value);
            Assert.AreEqual("Bijgewerkt", updated.Note);
            Assert.AreEqual(ResearchResultStatus.Definitief, updated.Status);
            Assert.HasCount(1, updated.Attachments);
            Assert.AreEqual("nieuw.pdf", updated.Attachments[0].FileName);

            var remainingAttachments = await DbContext.Set<Attachment>()
                .AsNoTracking()
                .Where(a => a.ResearchResultId == created.Id)
                .ToListAsync();

            Assert.HasCount(1, remainingAttachments);
            Assert.AreEqual("nieuw.pdf", remainingAttachments[0].FileName);
        }

        [TestMethod]
        public async Task DeleteResearchResultAsync_RemovesResultAndAttachmentsFromDatabase()
        {
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var specialistUserId = await GetUserIdByEmailAsync("devries@test.nl");
            var uploadedAt = new DateTime(2026, 12, 10, 14, 0, 0, DateTimeKind.Utc);

            var attachment1 = new Attachment
            {
                FileName = "bijlage-1.pdf",
                ContentType = "application/pdf",
                StorageKey = "dir/key-1",
                SizeInBytes = 1024,
                UploadedAt = uploadedAt,
                UploadedById = specialistUserId
            };

            var attachment2 = new Attachment
            {
                FileName = "bijlage-2.pdf",
                ContentType = "application/pdf",
                StorageKey = "dir/key-2",
                SizeInBytes = 2048,
                UploadedAt = uploadedAt,
                UploadedById = specialistUserId
            };

            var created = await AddResearchResultAsync(
                patientId: patientId,
                enteredById: specialistUserId,
                releasedAt: uploadedAt,
                type: "Bloedonderzoek",
                value: "Conceptwaarde",
                note: "Te verwijderen concept",
                status: ResearchResultStatus.Concept,
                attachments: [attachment1, attachment2]);

            var tracked = await _sut.GetResearchResultForUpdateAsync(created.Id);
            Assert.IsNotNull(tracked);

            await _sut.DeleteResearchResultAsync(tracked);

            var resultExists = await DbContext.Set<ResearchResult>()
                .AsNoTracking()
                .AnyAsync(r => r.Id == created.Id);

            var attachmentsExist = await DbContext.Set<Attachment>()
                .AsNoTracking()
                .AnyAsync(a => a.Id == attachment1.Id || a.Id == attachment2.Id);

            Assert.IsFalse(resultExists);
            Assert.IsFalse(attachmentsExist);
        }

        [TestMethod]
        public async Task DeleteResearchResultAsync_WithoutAttachments_RemovesResultFromDatabase()
        {
            var patientId = await GetPatientIdByEmailAsync("piet.pietersen@test.nl");
            var specialistUserId = await GetUserIdByEmailAsync("devries@test.nl");

            var created = await AddResearchResultAsync(
                patientId: patientId,
                enteredById: specialistUserId,
                releasedAt: new DateTime(2026, 12, 10, 14, 0, 0, DateTimeKind.Utc),
                type: "Bloedonderzoek",
                value: "Conceptwaarde",
                note: "Zonder bijlagen",
                status: ResearchResultStatus.Concept,
                attachments: []);

            var tracked = await _sut.GetResearchResultForUpdateAsync(created.Id);
            Assert.IsNotNull(tracked);

            await _sut.DeleteResearchResultAsync(tracked);

            var resultExists = await DbContext.Set<ResearchResult>()
                .AsNoTracking()
                .AnyAsync(r => r.Id == created.Id);

            Assert.IsFalse(resultExists);
        }
    }
}