using System.Text;
using Microsoft.Extensions.Configuration;
using Moq;

namespace Server.Tests.Tests.Unit.Dossier
{
    /// <summary>
    /// Unit tests voor <see cref="DossierService.GetAttachmentDownloadAsync"/>.
    /// </summary>
    [TestClass]
    public class AttachmentDownloadServiceTests
    {
        private Mock<IResearchResultRepository> _repositoryMock = null!;
        private Mock<IPatientRepository> _patientRepositoryMock = null!;
        private Mock<IPlanningRepository> _planningRepositoryMock = null!;
        private string _tempStorageRoot = null!;
        private DossierService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IResearchResultRepository>();
            _patientRepositoryMock = new Mock<IPatientRepository>();
            _planningRepositoryMock = new Mock<IPlanningRepository>();
            _tempStorageRoot = Path.Combine(Path.GetTempPath(), "MediSharpTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempStorageRoot);

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Attachments:StoragePath"] = _tempStorageRoot
                })
                .Build();

            _sut = new DossierService(_repositoryMock.Object, _patientRepositoryMock.Object, _planningRepositoryMock.Object, configuration);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_tempStorageRoot))
                Directory.Delete(_tempStorageRoot, recursive: true);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_UnknownUser_ThrowsKeyNotFoundException()
        {
            const int unknownUserId = 999;
            var attachmentId = Guid.NewGuid();
            var query = new PagedQuery();
            _ = query;

            _patientRepositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(unknownUserId))
                .ReturnsAsync((Patient?)null);

            _patientRepositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(unknownUserId))
                .ReturnsAsync((GeneralPractitioner?)null);

            await Assert.ThrowsAsync<KeyNotFoundException>(
                () => _sut.GetAttachmentDownloadAsync(attachmentId, unknownUserId, CancellationToken.None));

            _repositoryMock.Verify(
                r => r.GetResearchResultAttachmentAsyncForPatient(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
            _repositoryMock.Verify(
                r => r.GetResearchResultAttachmentAsyncForGeneralPractitioner(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_PatientAttachmentNotFoundOrNotOwned_ReturnsNull()
        {
            const int userId = 10;
            const int patientId = 42;
            var attachmentId = Guid.NewGuid();

            _patientRepositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync(new Patient { Id = patientId, UserId = userId });

            _patientRepositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                .ReturnsAsync((GeneralPractitioner?)null);

            _repositoryMock
                .Setup(r => r.GetResearchResultAttachmentAsyncForPatient(attachmentId, patientId, It.IsAny<CancellationToken>()))
                .ReturnsAsync((Attachment?)null);

            var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId, CancellationToken.None);

            Assert.IsNull(result);
            _repositoryMock.Verify(
                r => r.GetResearchResultAttachmentAsyncForPatient(attachmentId, patientId, It.IsAny<CancellationToken>()),
                Times.Once);
            _repositoryMock.Verify(
                r => r.GetResearchResultAttachmentAsyncForGeneralPractitioner(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_GeneralPractitionerAttachmentNotFoundOrUnassignedPatient_ReturnsNull()
        {
            const int userId = 25;
            const int gpId = 8;
            var attachmentId = Guid.NewGuid();

            _patientRepositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync((Patient?)null);

            _patientRepositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                .ReturnsAsync(new GeneralPractitioner { Id = gpId, UserId = userId });

            _repositoryMock
                .Setup(r => r.GetResearchResultAttachmentAsyncForGeneralPractitioner(attachmentId, gpId, It.IsAny<CancellationToken>()))
                .ReturnsAsync((Attachment?)null);

            var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId, CancellationToken.None);

            Assert.IsNull(result);
            _repositoryMock.Verify(
                r => r.GetResearchResultAttachmentAsyncForGeneralPractitioner(attachmentId, gpId, It.IsAny<CancellationToken>()),
                Times.Once);
            _repositoryMock.Verify(
                r => r.GetResearchResultAttachmentAsyncForPatient(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_PathTraversalInStorageKey_ReturnsNull()
        {
            const int userId = 10;
            const int patientId = 42;
            var outsideFile = Path.Combine(Path.GetTempPath(), $"outside-{Guid.NewGuid():N}.txt");
            await File.WriteAllTextAsync(outsideFile, "geheim");

            try
            {
                var relativeTraversal = Path.GetRelativePath(_tempStorageRoot, outsideFile);
                var attachmentId = Guid.NewGuid();
                var attachment = new Attachment
                {
                    Id = attachmentId,
                    FileName = "uitslag.txt",
                    ContentType = "text/plain",
                    StorageKey = relativeTraversal
                };

                _patientRepositoryMock
                    .Setup(r => r.GetPatientByUserIdAsync(userId))
                    .ReturnsAsync(new Patient { Id = patientId, UserId = userId });

                _patientRepositoryMock
                    .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                    .ReturnsAsync((GeneralPractitioner?)null);

                _repositoryMock
                    .Setup(r => r.GetResearchResultAttachmentAsyncForPatient(attachmentId, patientId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(attachment);

                var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId, CancellationToken.None);

                Assert.IsNull(result);
            }
            finally
            {
                if (File.Exists(outsideFile))
                    File.Delete(outsideFile);
            }
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_MissingFileOnDisk_ReturnsNull()
        {
            const int userId = 10;
            const int patientId = 42;
            var attachmentId = Guid.NewGuid();
            var attachment = new Attachment
            {
                Id = attachmentId,
                FileName = "ontbrekend.pdf",
                ContentType = "application/pdf",
                StorageKey = Path.Combine("nonexistent-dir", "missing-file")
            };

            _patientRepositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync(new Patient { Id = patientId, UserId = userId });

            _patientRepositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                .ReturnsAsync((GeneralPractitioner?)null);

            _repositoryMock
                .Setup(r => r.GetResearchResultAttachmentAsyncForPatient(attachmentId, patientId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(attachment);

            var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId, CancellationToken.None);

            Assert.IsNull(result);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_ValidPatientAttachment_ReturnsStreamMetadataAndContent()
        {
            const int userId = 10;
            const int patientId = 42;
            const string expectedContent = "PDF-inhoud-test";
            var dirKey = Guid.NewGuid().ToString("N");
            var fileKey = Guid.NewGuid().ToString("N");
            var storageDir = Path.Combine(_tempStorageRoot, dirKey);
            Directory.CreateDirectory(storageDir);
            var diskPath = Path.Combine(storageDir, fileKey);
            await File.WriteAllTextAsync(diskPath, expectedContent, Encoding.UTF8);

            var attachmentId = Guid.NewGuid();
            var attachment = new Attachment
            {
                Id = attachmentId,
                FileName = "bloedonderzoek.pdf",
                ContentType = "application/pdf",
                StorageKey = Path.Combine(dirKey, fileKey)
            };

            _patientRepositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync(new Patient { Id = patientId, UserId = userId });

            _patientRepositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                .ReturnsAsync((GeneralPractitioner?)null);

            _repositoryMock
                .Setup(r => r.GetResearchResultAttachmentAsyncForPatient(attachmentId, patientId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(attachment);

            var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId, CancellationToken.None);

            Assert.IsNotNull(result);
            Assert.AreEqual("application/pdf", result.Value.ContentType);
            Assert.AreEqual("bloedonderzoek.pdf", result.Value.FileName);

            using var stream = result.Value.Content;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var actualContent = await reader.ReadToEndAsync();
            Assert.AreEqual(expectedContent, actualContent);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_ValidGeneralPractitionerAttachment_ReturnsStreamMetadataAndContent()
        {
            const int userId = 25;
            const int gpId = 8;
            const string expectedContent = "Huisarts-bijlage-test";
            var dirKey = Guid.NewGuid().ToString("N");
            var fileKey = Guid.NewGuid().ToString("N");
            var storageDir = Path.Combine(_tempStorageRoot, dirKey);
            Directory.CreateDirectory(storageDir);
            var diskPath = Path.Combine(storageDir, fileKey);
            await File.WriteAllTextAsync(diskPath, expectedContent, Encoding.UTF8);

            var attachmentId = Guid.NewGuid();
            var attachment = new Attachment
            {
                Id = attachmentId,
                FileName = "longfunctie.pdf",
                ContentType = "application/pdf",
                StorageKey = Path.Combine(dirKey, fileKey)
            };

            _patientRepositoryMock
                .Setup(r => r.GetPatientByUserIdAsync(userId))
                .ReturnsAsync((Patient?)null);

            _patientRepositoryMock
                .Setup(r => r.GetGeneralPractitionerByUserIdAsync(userId))
                .ReturnsAsync(new GeneralPractitioner { Id = gpId, UserId = userId });

            _repositoryMock
                .Setup(r => r.GetResearchResultAttachmentAsyncForGeneralPractitioner(attachmentId, gpId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(attachment);

            var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId, CancellationToken.None);

            Assert.IsNotNull(result);
            Assert.AreEqual("application/pdf", result.Value.ContentType);
            Assert.AreEqual("longfunctie.pdf", result.Value.FileName);

            using var stream = result.Value.Content;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var actualContent = await reader.ReadToEndAsync();
            Assert.AreEqual(expectedContent, actualContent);
        }
    }
}
