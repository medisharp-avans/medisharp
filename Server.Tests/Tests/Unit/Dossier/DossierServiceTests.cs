using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Moq;
using Server.Models.DTO.Requests.SpecialistPortal;
using Server.Models.DTO.Responses;

namespace Server.Tests.Tests.Unit.Dossier
{
    /// <summary>
    /// Unit tests voor <see cref="DossierService"/> (ophalen, aanmaken en bewerken van onderzoeksresultaten).
    /// </summary>
    [TestClass]
    public class DossierServiceTests
    {
        private Mock<IResearchResultRepository> _repositoryMock = null!;
        private Mock<IPlanningRepository> _planningRepositoryMock = null!;
        private Mock<IPatientRepository> _patientRepositoryMock = null!;
        private IConfiguration _configuration = null!;
        private DossierService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IResearchResultRepository>();
            _planningRepositoryMock = new Mock<IPlanningRepository>();
            _patientRepositoryMock = new Mock<IPatientRepository>();
            _configuration = new ConfigurationBuilder().Build();
            _sut = new DossierService(
                _repositoryMock.Object,
                _patientRepositoryMock.Object,
                _planningRepositoryMock.Object,
                _configuration);
        }

        [TestMethod]
        public async Task GetResearchResult_ExistingPatient_ReturnsPagedResultsFromPatientMethod()
        {
            const int userId = 10;
            const int patientId = 42;
            const ResearchResultStatus status = ResearchResultStatus.Definitief;
            var query = new PagedQuery { Page = 2, PageSize = 10, Search = "Bloed" };

            var expectedResult = new PagedResult<ResearchResultOverviewResponseDTO>
            {
                Page = 2,
                PageSize = 10,
                TotalCount = 12,
                Items =
                [
                    new ResearchResultOverviewResponseDTO
                    {
                        Id = 104,
                        Status = ResearchResultStatus.Definitief,
                        Type = "Bloedonderzoek",
                        Value = "HbA1c: 42 mmol/mol",
                        Note = "Binnen referentiewaarde",
                        ReleasedAt = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc),
                        EnteredByName = "Dr. De Vries",
                        Attachments = []
                    }
                ]
            };

            _patientRepositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync(new Patient { Id = patientId, UserId = userId });

            _patientRepositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                .ReturnsAsync((GeneralPractitioner?)null);

            _repositoryMock
                .Setup(r => r.GetResearchResultsPagedForPatientAsync(patientId, query, status))
                .ReturnsAsync(expectedResult);

            var result = await _sut.GetResearchResultsAsync(query, userId, status);

            Assert.AreEqual(2, result.Page);
            Assert.AreEqual(10, result.PageSize);
            Assert.AreEqual(12, result.TotalCount);
            Assert.AreEqual(1, result.Items.Count);
            Assert.AreEqual(104, result.Items[0].Id);
            Assert.AreEqual("Bloedonderzoek", result.Items[0].Type);
            Assert.AreEqual("Dr. De Vries", result.Items[0].EnteredByName);

            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForPatientAsync(patientId, query, status),
                Times.Once);
            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForGeneralPractitionerAsync(
                    It.IsAny<int>(),
                    It.IsAny<PagedQuery>(),
                    It.IsAny<ResearchResultStatus?>()),
                Times.Never);
        }

        [TestMethod]
        public async Task GetResearchResult_ExistingGeneralPractitioner_ReturnsPagedResultsFromGpMethod()
        {
            const int userId = 25;
            const int gpId = 8;
            const ResearchResultStatus status = ResearchResultStatus.Definitief;
            var query = new PagedQuery { Page = 1, PageSize = 10 };

            var expectedResult = new PagedResult<ResearchResultOverviewResponseDTO>
            {
                Page = 1,
                PageSize = 10,
                TotalCount = 1,
                Items =
                [
                    new ResearchResultOverviewResponseDTO
                    {
                        Id = 10,
                        Status = ResearchResultStatus.Definitief,
                        Type = "Longfunctie",
                        Value = "FEV1 92%",
                        Note = "Zie ook de notitie bij de afspraak.",
                        ReleasedAt = new DateTime(2026, 11, 5, 13, 30, 0),
                        EnteredByName = "Dr. Bos",
                        Attachments = []
                    }
                ]
            };

            _patientRepositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync((Patient?)null);

            _patientRepositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                .ReturnsAsync(new GeneralPractitioner { Id = gpId, UserId = userId });

            _repositoryMock
                .Setup(r => r.GetResearchResultsPagedForGeneralPractitionerAsync(gpId, query, status))
                .ReturnsAsync(expectedResult);

            var result = await _sut.GetResearchResultsAsync(query, userId, status);

            Assert.AreEqual(1, result.TotalCount);
            Assert.AreEqual(1, result.Items.Count);
            Assert.AreEqual(10, result.Items[0].Id);
            Assert.AreEqual("Longfunctie", result.Items[0].Type);

            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForGeneralPractitionerAsync(gpId, query, status),
                Times.Once);
            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForPatientAsync(
                    It.IsAny<int>(),
                    It.IsAny<PagedQuery>(),
                    It.IsAny<ResearchResultStatus?>()),
                Times.Never);
        }

        [TestMethod]
        public async Task GetResearchResult_UnknownUser_ThrowsKeyNotFoundExceptionAndDoesNotQueryResults()
        {
            const int unknownUserId = 999;
            const ResearchResultStatus status = ResearchResultStatus.Concept;
            var query = new PagedQuery();

            _patientRepositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(unknownUserId))
                .ReturnsAsync((Patient?)null);

            _patientRepositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(unknownUserId))
                .ReturnsAsync((GeneralPractitioner?)null);

            var exception = await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.GetResearchResultsAsync(query, unknownUserId, status));

            Assert.AreEqual(
                "De gebruiker die de actie wilde uitvoeren kon niet worden gevonden.",
                exception.Message);

            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForPatientAsync(
                    It.IsAny<int>(),
                    It.IsAny<PagedQuery>(),
                    It.IsAny<ResearchResultStatus?>()),
                Times.Never);
            _repositoryMock.Verify(
                r => r.GetResearchResultsPagedForGeneralPractitionerAsync(
                    It.IsAny<int>(),
                    It.IsAny<PagedQuery>(),
                    It.IsAny<ResearchResultStatus?>()),
                Times.Never);
        }

        [TestMethod]
        public async Task CreateResearchResultWithAttachment_MoreThanFiveAttachments_ThrowsArgumentException()
        {
            var files = Enumerable.Range(1, 6)
                .Select(i => CreateDummyFormFile($"bijlage-{i}.pdf"))
                .ToList();

            var dto = new CreateResearchResultsRequestDTO
            {
                PatientId = 1,
                Status = ResearchResultStatus.Concept,
                Type = "Bloedonderzoek",
                Attachments = files
            };

            await Assert.ThrowsAsync<ArgumentException>(
                () => _sut.CreateResearchResultWithAttachmentsAsync(dto, userId: 5));

            _repositoryMock.Verify(
                r => r.AddResearchResultAsync(It.IsAny<ResearchResult>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task CreateResearchResultWithAttachment_ValidConcept_CreatesResultAndReturnsDto()
        {
            const int specialistUserId = 5;
            const int patientId = 12;

            var dto = new CreateResearchResultsRequestDTO
            {
                PatientId = patientId,
                Status = ResearchResultStatus.Concept,
                Type = "  Bloedonderzoek  ",
                Value = "  HbA1c: 40 mmol/mol  ",
                Note = "  Conceptnotitie  "
            };

            var expectedDto = new ResearchResultOverviewResponseDTO
            {
                Id = 77,
                Status = ResearchResultStatus.Concept,
                Type = "Bloedonderzoek",
                Value = "HbA1c: 40 mmol/mol",
                Note = "Conceptnotitie",
                ReleasedAt = null,
                EnteredByName = "Dr. De Vries",
                Attachments = []
            };

            _patientRepositoryMock
                .Setup(r => r.PatientExistsAsync(patientId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(specialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = specialistUserId });

            ResearchResult? capturedEntity = null;
            _repositoryMock
                .Setup(r => r.AddResearchResultAsync(It.IsAny<ResearchResult>(), It.IsAny<CancellationToken>()))
                .Callback<ResearchResult, CancellationToken>((entity, _) => capturedEntity = entity)
                .ReturnsAsync(expectedDto);

            var result = await _sut.CreateResearchResultWithAttachmentsAsync(dto, specialistUserId);

            Assert.AreEqual(77, result.Id);
            Assert.AreEqual(ResearchResultStatus.Concept, result.Status);
            Assert.IsNotNull(capturedEntity);
            Assert.AreEqual("Bloedonderzoek", capturedEntity.Type);
            Assert.AreEqual("HbA1c: 40 mmol/mol", capturedEntity.Value);
            Assert.AreEqual("Conceptnotitie", capturedEntity.Note);
            Assert.IsNull(capturedEntity.ReleasedAt);
        }

        [TestMethod]
        public async Task UpdateResearchResultWithAttachmentsAsync_DifferentCreator_ThrowsKeyNotFoundException()
        {
            const int specialistUserId = 5;
            const int otherUserId = 99;
            const int resultId = 15;

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(specialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = specialistUserId });

            _repositoryMock
                .Setup(r => r.GetResearchResultForUpdateAsync(resultId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ResearchResult
                {
                    Id = resultId,
                    EnteredById = otherUserId,
                    Status = ResearchResultStatus.Concept,
                    Type = "Bloedonderzoek"
                });

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.UpdateResearchResultWithAttachmentsAsync(
                    resultId,
                    new UpdateResearchResultRequestDTO { Note = "Nieuwe notitie" },
                    specialistUserId));

            _repositoryMock.Verify(
                r => r.UpdateResearchResultAsync(
                    It.IsAny<ResearchResult>(),
                    It.IsAny<IReadOnlyCollection<Attachment>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task UpdateResearchResultWithAttachments_FinalStatus_ThrowsInvalidOperationException()
        {
            const int specialistUserId = 5;
            const int resultId = 15;

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(specialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = specialistUserId });

            _repositoryMock
                .Setup(r => r.GetResearchResultForUpdateAsync(resultId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ResearchResult
                {
                    Id = resultId,
                    EnteredById = specialistUserId,
                    Status = ResearchResultStatus.Definitief,
                    Type = "Bloedonderzoek"
                });

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => _sut.UpdateResearchResultWithAttachmentsAsync(
                    resultId,
                    new UpdateResearchResultRequestDTO { Note = "Aanpassing na definitief" },
                    specialistUserId));

            _repositoryMock.Verify(
                r => r.UpdateResearchResultAsync(
                    It.IsAny<ResearchResult>(),
                    It.IsAny<IReadOnlyCollection<Attachment>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task UpdateResearchResultWithAttachments_ResultingAttachmentsExceedFive_ThrowsArgumentException()
        {
            const int specialistUserId = 5;
            const int resultId = 15;

            var existingAttachments = Enumerable.Range(1, 4)
                .Select(_ => new Attachment
                {
                    Id = Guid.NewGuid(),
                    FileName = "bestaand.pdf",
                    ContentType = "application/pdf",
                    StorageKey = "dir/key",
                    SizeInBytes = 100
                })
                .ToList();

            var newFiles = new[]
            {
                CreateDummyFormFile("nieuw-1.pdf"),
                CreateDummyFormFile("nieuw-2.pdf")
            };

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(specialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = specialistUserId });

            _repositoryMock
                .Setup(r => r.GetResearchResultForUpdateAsync(resultId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ResearchResult
                {
                    Id = resultId,
                    EnteredById = specialistUserId,
                    Status = ResearchResultStatus.Concept,
                    Type = "Bloedonderzoek",
                    Attachments = existingAttachments
                });

            await Assert.ThrowsAsync<ArgumentException>(
                () => _sut.UpdateResearchResultWithAttachmentsAsync(
                    resultId,
                    new UpdateResearchResultRequestDTO { NewAttachments = newFiles },
                    specialistUserId));

            _repositoryMock.Verify(
                r => r.UpdateResearchResultAsync(
                    It.IsAny<ResearchResult>(),
                    It.IsAny<IReadOnlyCollection<Attachment>>(),
                    It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task UpdateResearchResultWithAttachments_PartialUpdateAndRemoveAttachment_UpdatesEntity()
        {
            const int specialistUserId = 5;
            const int resultId = 15;
            var removeId = Guid.NewGuid();
            var keepId = Guid.NewGuid();

            var existing = new ResearchResult
            {
                Id = resultId,
                EnteredById = specialistUserId,
                Status = ResearchResultStatus.Concept,
                Type = "Bloedonderzoek",
                Value = "Oude waarde",
                Note = "Oude notitie",
                Attachments =
                [
                    new Attachment { Id = removeId, FileName = "verwijder.pdf", ContentType = "application/pdf", StorageKey = "dir/rm", SizeInBytes = 10 },
                    new Attachment { Id = keepId, FileName = "behoud.pdf", ContentType = "application/pdf", StorageKey = "dir/keep", SizeInBytes = 20 }
                ]
            };

            var dto = new UpdateResearchResultRequestDTO
            {
                Value = "  Nieuwe waarde  ",
                RemoveAttachmentIds = [removeId]
            };

            var expectedDto = new ResearchResultOverviewResponseDTO
            {
                Id = resultId,
                Status = ResearchResultStatus.Concept,
                Type = "Bloedonderzoek",
                Value = "Nieuwe waarde",
                Note = "Oude notitie",
                EnteredByName = "Dr. De Vries",
                Attachments = []
            };

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(specialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = specialistUserId });

            _repositoryMock
                .Setup(r => r.GetResearchResultForUpdateAsync(resultId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(existing);

            IReadOnlyCollection<Attachment>? removedCapture = null;
            _repositoryMock
                .Setup(r => r.UpdateResearchResultAsync(
                    existing,
                    It.IsAny<IReadOnlyCollection<Attachment>>(),
                    It.IsAny<CancellationToken>()))
                .Callback<ResearchResult, IReadOnlyCollection<Attachment>, CancellationToken>((_, removed, _) => removedCapture = removed)
                .ReturnsAsync(expectedDto);

            var result = await _sut.UpdateResearchResultWithAttachmentsAsync(resultId, dto, specialistUserId);

            Assert.AreEqual("Nieuwe waarde", result.Value);
            Assert.AreEqual("Bloedonderzoek", existing.Type);
            Assert.AreEqual("Oude notitie", existing.Note);
            Assert.IsNotNull(removedCapture);
            Assert.AreEqual(1, removedCapture.Count);
            Assert.AreEqual(removeId, removedCapture.Single().Id);
        }

        [TestMethod]
        public async Task DeleteResearchResultAsync_NonSpecialistOrUnknownUser_ThrowsKeyNotFoundException()
        {
            const int userId = 99;
            const int resultId = 15;

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(userId))
                .ReturnsAsync((Specialist?)null);

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.DeleteResearchResultAsync(resultId, userId));

            _repositoryMock.Verify(
                r => r.GetResearchResultForUpdateAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
            _repositoryMock.Verify(
                r => r.DeleteResearchResultAsync(It.IsAny<ResearchResult>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task DeleteResearchResultAsync_MissingResearchResult_ThrowsKeyNotFoundException()
        {
            const int specialistUserId = 5;
            const int resultId = 15;

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(specialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = specialistUserId });

            _repositoryMock
                .Setup(r => r.GetResearchResultForUpdateAsync(resultId, It.IsAny<CancellationToken>()))
                .ReturnsAsync((ResearchResult?)null);

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.DeleteResearchResultAsync(resultId, specialistUserId));

            _repositoryMock.Verify(
                r => r.DeleteResearchResultAsync(It.IsAny<ResearchResult>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task DeleteResearchResultAsync_DifferentCreator_ThrowsKeyNotFoundException()
        {
            const int specialistUserId = 5;
            const int otherUserId = 99;
            const int resultId = 15;

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(specialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = specialistUserId });

            _repositoryMock
                .Setup(r => r.GetResearchResultForUpdateAsync(resultId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ResearchResult
                {
                    Id = resultId,
                    EnteredById = otherUserId,
                    Status = ResearchResultStatus.Concept,
                    Type = "Bloedonderzoek"
                });

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.DeleteResearchResultAsync(resultId, specialistUserId));

            _repositoryMock.Verify(
                r => r.DeleteResearchResultAsync(It.IsAny<ResearchResult>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task DeleteResearchResultAsync_FinalStatus_ThrowsInvalidOperationException()
        {
            const int specialistUserId = 5;
            const int resultId = 15;

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(specialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = specialistUserId });

            _repositoryMock
                .Setup(r => r.GetResearchResultForUpdateAsync(resultId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ResearchResult
                {
                    Id = resultId,
                    EnteredById = specialistUserId,
                    Status = ResearchResultStatus.Definitief,
                    Type = "Bloedonderzoek"
                });

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => _sut.DeleteResearchResultAsync(resultId, specialistUserId));

            _repositoryMock.Verify(
                r => r.DeleteResearchResultAsync(It.IsAny<ResearchResult>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task DeleteResearchResultAsync_ValidConceptWithAttachment_DeletesEntityAndRemovesFileFromDisk()
        {
            const int specialistUserId = 5;
            const int resultId = 15;

            var tempStorageRoot = Path.Combine(Path.GetTempPath(), "medisharp-unit-tests", Guid.NewGuid().ToString("N"));
            var subDir = "batch-1";
            var fileName = "bijlage.pdf";
            var fullSubDir = Path.Combine(tempStorageRoot, subDir);
            Directory.CreateDirectory(fullSubDir);
            var fullFilePath = Path.Combine(fullSubDir, fileName);
            await File.WriteAllBytesAsync(fullFilePath, "%PDF-1.4\n%%EOF"u8.ToArray());

            _configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Attachments:StoragePath"] = tempStorageRoot
                })
                .Build();

            _sut = new DossierService(
                _repositoryMock.Object,
                _patientRepositoryMock.Object,
                _planningRepositoryMock.Object,
                _configuration);

            var existing = new ResearchResult
            {
                Id = resultId,
                EnteredById = specialistUserId,
                Status = ResearchResultStatus.Concept,
                Type = "Bloedonderzoek",
                Attachments =
                [
                    new Attachment
                    {
                        Id = Guid.NewGuid(),
                        FileName = fileName,
                        ContentType = "application/pdf",
                        StorageKey = Path.Combine(subDir, fileName),
                        SizeInBytes = 15
                    }
                ]
            };

            _planningRepositoryMock
                .Setup(p => p.GetSpecialistAsync(specialistUserId))
                .ReturnsAsync(new Specialist { Id = 3, UserId = specialistUserId });

            _repositoryMock
                .Setup(r => r.GetResearchResultForUpdateAsync(resultId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(existing);

            _repositoryMock
                .Setup(r => r.DeleteResearchResultAsync(existing, It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);

            try
            {
                await _sut.DeleteResearchResultAsync(resultId, specialistUserId);

                _repositoryMock.Verify(
                    r => r.DeleteResearchResultAsync(existing, It.IsAny<CancellationToken>()),
                    Times.Once);
                Assert.IsFalse(File.Exists(fullFilePath));
            }
            finally
            {
                if (Directory.Exists(tempStorageRoot))
                {
                    Directory.Delete(tempStorageRoot, recursive: true);
                }
            }
        }

        private static IFormFile CreateDummyFormFile(string fileName)
        {
            var content = "%PDF-1.4\n%%EOF"u8.ToArray();
            var stream = new MemoryStream(content);
            return new FormFile(stream, 0, content.Length, "attachments", fileName)
            {
                Headers = new HeaderDictionary(),
                ContentType = "application/pdf"
            };
        }
    }
}