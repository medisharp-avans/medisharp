using Microsoft.Extensions.Configuration;

namespace Server.Tests.Tests.Unit.Dossier
{
    /// <summary>
    /// Unit tests voor <see cref="AttachmentStorageHelper.DeleteRemovedFilesFromDisk"/>.
    /// </summary>
    [TestClass]
    public class AttachmentStorageHelperTests
    {
        private string _root = null!;
        private IConfiguration _configuration = null!;

        [TestInitialize]
        public void Setup()
        {
            _root = Path.Combine(Path.GetTempPath(), "MediSharpTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            _configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Attachments:StoragePath"] = _root })
                .Build();
        }

        [TestCleanup]
        public void Cleanup()
        {
            if (Directory.Exists(_root))
                Directory.Delete(_root, recursive: true);
        }

        private Attachment CreateFile(string directoryKey, string fileName)
        {
            var directory = Path.Combine(_root, directoryKey);
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, fileName), "test");
            return new Attachment { Id = Guid.NewGuid(), FileName = fileName, ContentType = "application/pdf", StorageKey = $"{directoryKey}/{fileName}" };
        }

        [TestMethod]
        public void DeleteRemovedFilesFromDisk_LastFileInFolder_DeletesFileAndEmptyFolder()
        {
            var attachment = CreateFile("map1", "a.pdf");

            AttachmentStorageHelper.DeleteRemovedFilesFromDisk(_configuration, [attachment]);

            Assert.IsFalse(Directory.Exists(Path.Combine(_root, "map1")));
            Assert.IsTrue(Directory.Exists(_root));
        }

        [TestMethod]
        public void DeleteRemovedFilesFromDisk_FolderStillHasOtherFile_KeepsFolder()
        {
            var removed = CreateFile("map2", "a.pdf");
            CreateFile("map2", "b.pdf");

            AttachmentStorageHelper.DeleteRemovedFilesFromDisk(_configuration, [removed]);

            Assert.IsFalse(File.Exists(Path.Combine(_root, "map2", "a.pdf")));
            Assert.IsTrue(File.Exists(Path.Combine(_root, "map2", "b.pdf")));
        }

        [TestMethod]
        public void DeleteRemovedFilesFromDisk_MissingFile_DoesNotThrow()
        {
            var attachment = new Attachment { Id = Guid.NewGuid(), FileName = "a.pdf", ContentType = "application/pdf", StorageKey = "bestaat-niet/a.pdf" };

            AttachmentStorageHelper.DeleteRemovedFilesFromDisk(_configuration, [attachment]);
        }
    }
}
