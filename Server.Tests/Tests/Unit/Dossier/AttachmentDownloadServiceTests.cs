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
        private Mock<IPatientRepository> _repositoryMock = null!;
        private string _tempStorageRoot = null!;
        private DossierService _sut = null!;

        [TestInitialize]
        public void Setup()
        {
            _repositoryMock = new Mock<IPatientRepository>();
            _tempStorageRoot = Path.Combine(Path.GetTempPath(), "MediSharpTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempStorageRoot);

            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Attachments:StoragePath"] = _tempStorageRoot
                })
                .Build();

            _sut = new DossierService(_repositoryMock.Object, configuration);
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_tempStorageRoot))
                Directory.Delete(_tempStorageRoot, recursive: true);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_AttachmentNotFound_ReturnsNull()
        {
            var attachmentId = Guid.NewGuid();
            _repositoryMock
                .Setup(r => r.GetResearchResultAttachmentAsync(attachmentId, It.IsAny<CancellationToken>()))
                .ReturnsAsync((Attachment?)null);

            var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId: 10, CancellationToken.None);

            Assert.IsNull(result);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_WrongOwner_ReturnsNull()
        {
            var attachmentId = Guid.NewGuid();
            var attachment = new Attachment
            {
                Id = attachmentId,
                FileName = "uitslag.pdf",
                ContentType = "application/pdf",
                StorageKey = "dir1/file1",
                ResearchResult = new ResearchResult
                {
                    Patient = new Patient { UserId = 20 }
                }
            };

            _repositoryMock
                .Setup(r => r.GetResearchResultAttachmentAsync(attachmentId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(attachment);

            var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId: 10, CancellationToken.None);

            Assert.IsNull(result);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_PathTraversalInStorageKey_ReturnsNull()
        {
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
                    StorageKey = relativeTraversal,
                    ResearchResult = new ResearchResult
                    {
                        Patient = new Patient { UserId = 10 }
                    }
                };

                _repositoryMock
                    .Setup(r => r.GetResearchResultAttachmentAsync(attachmentId, It.IsAny<CancellationToken>()))
                    .ReturnsAsync(attachment);

                var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId: 10, CancellationToken.None);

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
            var attachmentId = Guid.NewGuid();
            var attachment = new Attachment
            {
                Id = attachmentId,
                FileName = "ontbrekend.pdf",
                ContentType = "application/pdf",
                StorageKey = Path.Combine("nonexistent-dir", "missing-file"),
                ResearchResult = new ResearchResult
                {
                    Patient = new Patient { UserId = 10 }
                }
            };

            _repositoryMock
                .Setup(r => r.GetResearchResultAttachmentAsync(attachmentId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(attachment);

            var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId: 10, CancellationToken.None);

            Assert.IsNull(result);
        }

        [TestMethod]
        public async Task GetAttachmentDownloadAsync_ValidOwnedAttachment_ReturnsStreamMetadataAndContent()
        {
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
                StorageKey = Path.Combine(dirKey, fileKey),
                ResearchResult = new ResearchResult
                {
                    Patient = new Patient { UserId = 10 }
                }
            };

            _repositoryMock
                .Setup(r => r.GetResearchResultAttachmentAsync(attachmentId, It.IsAny<CancellationToken>()))
                .ReturnsAsync(attachment);

            var result = await _sut.GetAttachmentDownloadAsync(attachmentId, userId: 10, CancellationToken.None);

            Assert.IsNotNull(result);
            Assert.AreEqual("application/pdf", result.Value.ContentType);
            Assert.AreEqual("bloedonderzoek.pdf", result.Value.FileName);

            using var stream = result.Value.Content;
            using var reader = new StreamReader(stream, Encoding.UTF8);
            var actualContent = await reader.ReadToEndAsync();
            Assert.AreEqual(expectedContent, actualContent);
        }
    }
}