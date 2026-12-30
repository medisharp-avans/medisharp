using System.ComponentModel.DataAnnotations;
using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Server.Extensions;
using Server.Options;

namespace Server.Tests.Tests.Unit.Management
{
    /// <summary>The backup schedule and the retention periods (BEH-05), with real files and without a database.</summary>
    [TestClass]
    [TestCategory("BEH-05")]
    public class BackupServiceTests : TestBase
    {
        private string _root = null!;
        private string _backupFolder = null!;
        private string _attachmentFolder = null!;
        private List<Backup> _registered = null!;
        private Mock<IBackupRepository> _repositoryMock = null!;

        [TestInitialize]
        public void Setup()
        {
            _root = Directory.CreateTempSubdirectory("medisharp-backup-tests-").FullName;
            _backupFolder = Path.Combine(_root, "backups");
            _attachmentFolder = Path.Combine(_root, "attachments");
            _registered = [];

            _repositoryMock = new Mock<IBackupRepository>();
            _repositoryMock.Setup(r => r.GetActiveAsync(It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => _registered.Where(b => b.DeletedAt is null).OrderByDescending(b => b.CreatedAt).ToList());
            _repositoryMock.Setup(r => r.AddAsync(It.IsAny<Backup>()))
                .Callback((Backup backup) => _registered.Add(backup)).Returns(Task.CompletedTask);
            _repositoryMock.Setup(r => r.CopyDatabaseAsync(It.IsAny<Func<string, Stream, Task>>(), It.IsAny<CancellationToken>()))
                .Returns((Func<string, Stream, Task> save, CancellationToken _) =>
                    save("database-1.bak", new MemoryStream(Encoding.UTF8.GetBytes("database"))));
        }

        [TestCleanup]
        public void RemoveFiles() => Directory.Delete(_root, recursive: true);

        #region Helpers

        /// <summary>Runs the schedule at this moment in Dutch time.</summary>
        private Task<Backup?> RunAtAsync(DateTime dutchTime, bool enabled = true, bool withFolder = true)
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"{FeatureFlags.SectionName}:{Feature.Backups}"] = enabled.ToString(),
                ["Attachments:StoragePath"] = _attachmentFolder
            }).Build();
            var options = new BackupOptions { Directory = withFolder ? _backupFolder : "" };
            return new BackupService(_repositoryMock.Object, Microsoft.Extensions.Options.Options.Create(options), configuration,
                FixedTimeProvider.AtDutchTime(dutchTime), NullLogger<BackupService>.Instance).RunScheduleAsync();
        }

        /// <summary>Adds an earlier backup with its file, made at 03:00 Dutch time.</summary>
        private Backup AddExisting(BackupType type, DateTime date, bool registered = true)
        {
            Directory.CreateDirectory(_backupFolder);
            var createdAt = ConvertDateTimeTo.UtcTime(date.Date.AddHours(3));
            var backup = new Backup
            {
                Type = type,
                CreatedAt = createdAt,
                FilePath = $"medisharp-{createdAt:yyyyMMdd'T'HHmmss'Z'}-{type.ToString().ToLowerInvariant()}.zip"
            };
            File.WriteAllText(PathOf(backup), "backup");
            if (registered) _registered.Add(backup);
            return backup;
        }

        private string PathOf(Backup backup) => Path.Combine(_backupFolder, backup.FilePath);

        private void FailDatabaseCopy() => _repositoryMock
            .Setup(r => r.CopyDatabaseAsync(It.IsAny<Func<string, Stream, Task>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Disk full"));

        #endregion

        #region AC-BEH-05_1: daily backup

        [TestMethod]
        [TestCategory("AC-BEH-05_1")]
        public async Task RunSchedule_DayHasPassed_MakesBackup()
        {
            await RunAtAsync(new DateTime(2026, 12, 23, 3, 0, 0));

            var backup = await RunAtAsync(new DateTime(2026, 12, 24, 3, 0, 0));

            Assert.IsNotNull(backup);
            Assert.IsTrue(File.Exists(PathOf(backup)));
            Assert.HasCount(2, _registered);
        }

        [TestMethod]
        [TestCategory("AC-BEH-05_1")]
        public async Task RunSchedule_BackupContainsDatabaseAndAttachments()
        {
            Directory.CreateDirectory(Path.Combine(_attachmentFolder, "referral"));
            await File.WriteAllTextAsync(Path.Combine(_attachmentFolder, "referral", "file"), "attachment");

            var backup = await RunAtAsync(new DateTime(2026, 12, 23, 3, 0, 0));

            using var archive = ZipFile.OpenRead(PathOf(backup!));
            CollectionAssert.AreEqual(new[] { "database-1.bak", "attachments/referral/file" },
                archive.Entries.Select(entry => entry.FullName).ToArray());
            using var reader = new StreamReader(archive.Entries[1].Open());
            Assert.AreEqual("attachment", await reader.ReadToEndAsync());
        }

        [TestMethod]
        [DataRow(24, 2, 59, false, DisplayName = "Just before the time of the next backup")]
        [DataRow(24, 3, 0, true, DisplayName = "At the time of the next backup")]
        [DataRow(26, 14, 0, true, DisplayName = "Server was down at the time of the backup")]
        public async Task RunSchedule_OnlyWhenDue(int day, int hour, int minute, bool expected)
        {
            AddExisting(BackupType.Yearly, new DateTime(2026, 12, 23));

            var backup = await RunAtAsync(new DateTime(2026, 12, day, hour, minute, 0));

            Assert.AreEqual(expected, backup is not null);
        }

        [TestMethod]
        [DataRow(2027, 3, 28, DisplayName = "Start of summer time")]
        [DataRow(2027, 10, 31, DisplayName = "End of summer time")]
        public async Task RunSchedule_ClockChange_MakesOneBackup(int year, int month, int day)
        {
            var date = new DateTime(year, month, day);
            AddExisting(BackupType.Daily, date.AddDays(-1));

            Assert.IsNotNull(await RunAtAsync(date.AddHours(3)));
            Assert.IsNull(await RunAtAsync(date.AddHours(3).AddMinutes(15)));
        }

        [TestMethod]
        [DataRow(false, true, DisplayName = "Feature is off")]
        [DataRow(true, false, DisplayName = "No folder is set")]
        public async Task RunSchedule_NotSetUp_DoesNothing(bool enabled, bool withFolder)
        {
            var expired = AddExisting(BackupType.Daily, new DateTime(2026, 1, 1));

            Assert.IsNull(await RunAtAsync(new DateTime(2026, 12, 23, 3, 0, 0), enabled, withFolder));

            Assert.IsTrue(File.Exists(PathOf(expired)));
            Assert.HasCount(1, _registered);
        }

        [TestMethod]
        public async Task RunSchedule_BackupFails_LeavesNoFileAndTriesAgain()
        {
            FailDatabaseCopy();
            var now = new DateTime(2026, 12, 23, 3, 0, 0);

            await Assert.ThrowsExactlyAsync<IOException>(() => RunAtAsync(now));

            Assert.IsEmpty(Directory.GetFiles(_backupFolder));
            Assert.IsEmpty(_registered);
            await Assert.ThrowsExactlyAsync<IOException>(() => RunAtAsync(now.AddMinutes(15)));
        }

        #endregion

        #region AC-BEH-05_2: expired backups

        [TestMethod]
        [TestCategory("AC-BEH-05_2")]
        [DataRow(BackupType.Daily, "2026-12-13", false, DisplayName = "Daily of 10 days old stays")]
        [DataRow(BackupType.Daily, "2026-12-12", true, DisplayName = "Daily of 11 days old is deleted")]
        [DataRow(BackupType.Monthly, "2026-02-23", false, DisplayName = "Monthly of 10 months old stays")]
        [DataRow(BackupType.Monthly, "2026-02-22", true, DisplayName = "Monthly older than 10 months is deleted")]
        [DataRow(BackupType.Yearly, "2016-12-23", false, DisplayName = "Yearly of 10 years old stays")]
        [DataRow(BackupType.Yearly, "2016-12-22", true, DisplayName = "Yearly older than 10 years is deleted")]
        public async Task RunSchedule_DeletesOnlyExpiredBackups(BackupType type, string date, bool deleted)
        {
            var old = AddExisting(type, DateTime.Parse(date, System.Globalization.CultureInfo.InvariantCulture));

            await RunAtAsync(new DateTime(2026, 12, 23, 3, 5, 0));

            Assert.AreEqual(deleted, !File.Exists(PathOf(old)));
            Assert.AreEqual(deleted, old.DeletedAt is not null);
        }

        [TestMethod]
        public async Task RunSchedule_BackupFails_StillCleansUpButKeepsNewest()
        {
            var expired = AddExisting(BackupType.Daily, new DateTime(2026, 11, 1));
            var newest = AddExisting(BackupType.Daily, new DateTime(2026, 11, 2));
            FailDatabaseCopy();

            await Assert.ThrowsExactlyAsync<IOException>(() => RunAtAsync(new DateTime(2026, 12, 23, 3, 0, 0)));

            Assert.IsFalse(File.Exists(PathOf(expired)));
            Assert.IsTrue(File.Exists(PathOf(newest)));
        }

        [TestMethod]
        public async Task RunSchedule_LeavesOtherFilesAlone()
        {
            Directory.CreateDirectory(_backupFolder);
            var other = Path.Combine(_backupFolder, "medisharp-20100101-daily.zip");
            await File.WriteAllTextAsync(other, "not made by the schedule");

            await RunAtAsync(new DateTime(2026, 12, 23, 3, 0, 0));

            Assert.IsTrue(File.Exists(other));
        }

        /// <summary>
        /// Runs the schedule every day for two years: this is what the system administrator finds in the folder.
        /// </summary>
        [TestMethod]
        public async Task RunSchedule_TwoYears_KeepsRollingSchedule()
        {
            var last = new DateTime(2028, 12, 23, 3, 0, 0);
            for (var day = new DateTime(2026, 12, 23, 3, 0, 0); day <= last; day = day.AddDays(1))
                await RunAtAsync(day);

            var kept = _registered.Where(b => b.DeletedAt is null).ToLookup(b => b.Type);
            // Today and the 10 days before it; March to December; 2026, 2027 and 2028.
            Assert.HasCount(11, kept[BackupType.Daily]);
            Assert.HasCount(10, kept[BackupType.Monthly]);
            Assert.HasCount(3, kept[BackupType.Yearly]);
            Assert.HasCount(24, Directory.GetFiles(_backupFolder));
        }

        #endregion

        #region Type and registration

        [TestMethod]
        [DataRow("2026-12-22", BackupType.Yearly, "2026-12-23", BackupType.Daily)]
        [DataRow("2026-12-31", BackupType.Daily, "2027-01-01", BackupType.Yearly)]
        [DataRow("2027-01-01", BackupType.Yearly, "2027-02-01", BackupType.Monthly)]
        [DataRow("2027-01-01", BackupType.Yearly, "2027-02-03", BackupType.Monthly, DisplayName = "First days of the month were missed")]
        public async Task RunSchedule_ChoosesType(string previousDate, BackupType previousType, string date, BackupType expected)
        {
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            AddExisting(previousType, DateTime.Parse(previousDate, culture));

            var backup = await RunAtAsync(DateTime.Parse(date, culture).AddHours(3));

            Assert.AreEqual(expected, backup!.Type);
        }

        [TestMethod]
        public async Task RunSchedule_UnknownBackupFile_IsRegisteredAndCleanedUp()
        {
            var expired = AddExisting(BackupType.Daily, new DateTime(2026, 11, 1), registered: false);

            await RunAtAsync(new DateTime(2026, 12, 23, 3, 0, 0));

            Assert.IsFalse(File.Exists(PathOf(expired)));
            Assert.IsNotNull(_registered.Single(b => b.FilePath == expired.FilePath).DeletedAt);
        }

        [TestMethod]
        public async Task RunSchedule_BackupFileOfTodayIsGone_MakesNewBackup()
        {
            var lost = AddExisting(BackupType.Yearly, new DateTime(2026, 12, 23));
            File.Delete(PathOf(lost));

            var backup = await RunAtAsync(new DateTime(2026, 12, 23, 12, 0, 0));

            Assert.AreEqual(BackupType.Yearly, backup!.Type);
            Assert.IsNotNull(lost.DeletedAt);
        }

        [TestMethod]
        public void Options_RetentionOfZero_IsInvalid()
        {
            var options = new BackupOptions { DailyRetentionDays = 0 };

            Assert.IsFalse(Validator.TryValidateObject(options, new ValidationContext(options), null, validateAllProperties: true));
        }

        #endregion
    }
}
