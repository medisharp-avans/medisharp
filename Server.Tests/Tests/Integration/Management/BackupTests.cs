using System.IO.Compression;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Server.Extensions;
using Server.Options;
using Server.Tests.TestDb;

namespace Server.Tests.Tests.Integration.Management
{
    /// <summary>A backup of a real SQL Server database (BEH-05).</summary>
    [TestClass]
    [TestCategory("BEH-05")]
    public class BackupTests : DatabaseTestBase
    {
        private string _root = null!;
        private string _backupFolder = null!;

        [TestInitialize]
        public void CreateFolder()
        {
            _root = Directory.CreateTempSubdirectory("medisharp-backup-tests-").FullName;
            _backupFolder = Path.Combine(_root, "backups");
        }

        [TestCleanup]
        public void RemoveFolder() => Directory.Delete(_root, recursive: true);

        private BackupService CreateService(DateTime dutchTime)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{FeatureFlags.SectionName}:{Feature.Backups}"] = "true",
                ["Attachments:StoragePath"] = Path.Combine(_root, "attachments")
            }).Build();
            return new BackupService(new BackupRepository(DbContext, NullLogger<BackupRepository>.Instance),
                Microsoft.Extensions.Options.Options.Create(new BackupOptions { Directory = _backupFolder }), configuration,
                FixedTimeProvider.AtDutchTime(dutchTime), NullLogger<BackupService>.Instance);
        }

        [TestMethod]
        [TestCategory("AC-BEH-05_1")]
        public async Task RunSchedule_MakesSqlServerBackupAndRegistersIt()
        {
            var backup = await CreateService(new DateTime(2026, 12, 23, 3, 0, 0)).RunScheduleAsync();

            await using var archive = await ZipFile.OpenReadAsync(Path.Combine(_backupFolder, backup!.FilePath));
            var database = archive.GetEntry("database-1.bak");
            Assert.IsNotNull(database);
            await using var content = await database.OpenAsync();
            var header = new byte[4];
            await content.ReadExactlyAsync(header);
            // Every SQL Server backup starts with the signature of the Microsoft Tape Format.
            Assert.AreEqual("TAPE", Encoding.ASCII.GetString(header));

            var registered = await DbContext.Set<Backup>().AsNoTracking().SingleAsync();
            Assert.AreEqual(backup.FilePath, registered.FilePath);
            Assert.AreEqual(BackupType.Yearly, registered.Type);
            Assert.IsNull(registered.DeletedAt);
        }

        [TestMethod]
        public async Task RunSchedule_LeavesNoCopyOnDatabaseServer()
        {
            await CreateService(new DateTime(2026, 12, 23, 3, 0, 0)).RunScheduleAsync();

            var files = await TestDatabase.QueryAsync("""
                SELECT file_exists.file_exists
                FROM msdb.dbo.backupset AS backup_set
                JOIN msdb.dbo.backupmediafamily AS media ON media.media_set_id = backup_set.media_set_id
                CROSS APPLY sys.dm_os_file_exists(media.physical_device_name) AS file_exists
                WHERE backup_set.database_name = DB_NAME()
                """);
            Assert.AreNotEqual(0, files.Rows.Count);
            Assert.IsTrue(files.Rows.Cast<System.Data.DataRow>().All(row => Convert.ToInt32(row[0]) == 0));
        }

        [TestMethod]
        [TestCategory("AC-BEH-05_2")]
        public async Task RunSchedule_DeletesExpiredBackupAndKeepsItsRegistration()
        {
            var first = await CreateService(new DateTime(2026, 12, 1, 3, 0, 0)).RunScheduleAsync();
            var expired = await CreateService(new DateTime(2026, 12, 2, 3, 0, 0)).RunScheduleAsync();
            Assert.AreEqual(BackupType.Daily, expired!.Type);

            await CreateService(new DateTime(2026, 12, 23, 3, 0, 0)).RunScheduleAsync();

            Assert.IsFalse(File.Exists(Path.Combine(_backupFolder, expired.FilePath)));
            Assert.IsTrue(File.Exists(Path.Combine(_backupFolder, first!.FilePath)));
            var rows = await DbContext.Set<Backup>().AsNoTracking().OrderBy(b => b.CreatedAt).ToListAsync();
            CollectionAssert.AreEqual(new[] { false, true, false }, rows.Select(b => b.DeletedAt != null).ToArray());
        }
    }
}
