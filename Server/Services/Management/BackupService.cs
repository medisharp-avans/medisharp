using System.Globalization;
using System.IO.Compression;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Server.Extensions;
using Server.Options;

namespace Server.Services.Management
{
    /// <summary>
    /// Stores the database and the attachments together in one zip file per backup (BEH-05).
    /// The first backup of a year is the yearly one, the first of a month the monthly one, all others are daily.
    /// </summary>
    public partial class BackupService(
        IBackupRepository repository,
        IOptions<BackupOptions> options,
        IConfiguration configuration,
        TimeProvider clock,
        ILogger<BackupService> logger) : IBackupService
    {
        private const string TimestampFormat = "yyyyMMdd'T'HHmmss'Z'";
        private const string PartialExtension = ".partial";

        private readonly BackupOptions _options = options.Value;

        /// <inheritdoc />
        public async Task<Backup?> RunScheduleAsync(CancellationToken cancellationToken = default)
        {
            if (!configuration.IsFeatureEnabled(Feature.Backups) || string.IsNullOrWhiteSpace(_options.Directory))
                return null;

            Directory.CreateDirectory(_options.Directory);
            var backups = await SynchronizeWithFilesAsync(cancellationToken);
            if (!IsBackupDue(backups))
                return null;

            Backup? created = null;
            try
            {
                created = await CreateBackupAsync(backups, cancellationToken);
                backups.Add(created);
            }
            finally
            {
                // Also after a failed backup: the disk can be full, and cleaning up makes room for the next attempt.
                if (!cancellationToken.IsCancellationRequested)
                    await DeleteExpiredAsync(backups);
            }

            return created;
        }

        /// <summary>
        /// Makes the registration equal to the files in the folder. They differ after restoring an older database, or
        /// when someone moved a file. Without this, unknown files would stay forever and a lost backup would seem to exist.
        /// </summary>
        /// <returns>The backups that have a file.</returns>
        private async Task<List<Backup>> SynchronizeWithFilesAsync(CancellationToken cancellationToken)
        {
            var files = Directory.EnumerateFiles(_options.Directory).Select(path => Path.GetFileName(path)).ToHashSet();
            var backups = await repository.GetActiveAsync(cancellationToken);

            foreach (var missing in backups.Where(backup => !files.Contains(backup.FilePath)).ToList())
            {
                logger.LogWarning("Backup file {File} is missing.", missing.FilePath);
                missing.DeletedAt = clock.GetUtcNow().UtcDateTime;
                backups.Remove(missing);
            }

            foreach (var file in files.Except(backups.Select(backup => backup.FilePath)).ToList())
            {
                if (ParseFileName(file) is not { } unknown) continue;
                await repository.AddAsync(unknown);
                backups.Add(unknown);
            }

            await repository.SaveChangesAsync();
            return backups;
        }

        /// <summary>Whether there is no backup yet since the last time the schedule asked for one.</summary>
        private bool IsBackupDue(List<Backup> backups)
        {
            var now = ConvertDateTimeTo.DutchTime(clock.GetUtcNow().UtcDateTime);
            var scheduled = now.Date + _options.Time.ToTimeSpan();
            if (scheduled > now) scheduled = scheduled.AddDays(-1);

            return !backups.Any(backup => ConvertDateTimeTo.DutchTime(backup.CreatedAt) >= scheduled);
        }

        /// <summary>Writes the backup file and registers it. The file only gets its final name when it is complete.</summary>
        private async Task<Backup> CreateBackupAsync(List<Backup> backups, CancellationToken cancellationToken)
        {
            // Left behind when the server stopped in the middle of a backup.
            foreach (var partial in Directory.EnumerateFiles(_options.Directory, $"medisharp-*.zip{PartialExtension}"))
                File.Delete(partial);

            // Whole seconds, because the time is also part of the file name.
            var now = clock.GetUtcNow().UtcDateTime;
            var createdAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));
            var type = GetTypeOfNextBackup(backups, createdAt);
            var timestamp = createdAt.ToString(TimestampFormat, CultureInfo.InvariantCulture);
            var backup = new Backup
            {
                Type = type,
                CreatedAt = createdAt,
                FilePath = $"medisharp-{timestamp}-{type.ToString().ToLowerInvariant()}.zip"
            };

            var path = Path.Combine(_options.Directory, backup.FilePath);
            var partialPath = path + PartialExtension;
            try
            {
                await WriteArchiveAsync(partialPath, cancellationToken);
                File.Move(partialPath, path);
            }
            catch
            {
                File.Delete(partialPath);
                throw;
            }

            await repository.AddAsync(backup);
            await repository.SaveChangesAsync();
            logger.LogInformation("Backup {File} is made.", backup.FilePath);
            return backup;
        }

        /// <summary>
        /// Adds the database first and the attachments after it: a file is stored before its record,
        /// so every attachment in the database copy is also in the backup.
        /// </summary>
        private async Task WriteArchiveAsync(string path, CancellationToken cancellationToken)
        {
            var fileOptions = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Options = FileOptions.Asynchronous };
            // The backup holds medical data: only the account of the server may read it.
            if (!OperatingSystem.IsWindows())
                fileOptions.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;

            await using var output = new FileStream(path, fileOptions);
            await using (var archive = await ZipArchive.CreateAsync(
                output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancellationToken))
            {
                await repository.CopyDatabaseAsync(
                    (name, content) => AddEntryAsync(archive, name, content, cancellationToken), cancellationToken);
                await AddAttachmentsAsync(archive, cancellationToken);
            }

            output.Flush(flushToDisk: true);
        }

        private async Task AddAttachmentsAsync(ZipArchive archive, CancellationToken cancellationToken)
        {
            var root = AttachmentStorageHelper.GetStorageRoot(configuration);
            if (!Directory.Exists(root)) return;

            foreach (var path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToList())
            {
                FileStream content;
                try
                {
                    content = File.OpenRead(path);
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
                {
                    // A referral that was not saved removes its files again, so they do not belong in the backup.
                    continue;
                }

                await using (content)
                {
                    var name = "attachments/" + Path.GetRelativePath(root, path).Replace('\\', '/');
                    await AddEntryAsync(archive, name, content, cancellationToken);
                }
            }
        }

        private static async Task AddEntryAsync(ZipArchive archive, string name, Stream content, CancellationToken cancellationToken)
        {
            await using var target = await archive.CreateEntry(name, CompressionLevel.Fastest).OpenAsync(cancellationToken);
            await content.CopyToAsync(target, cancellationToken);
        }

        /// <summary>A yearly backup also counts as the backup of its month.</summary>
        private static BackupType GetTypeOfNextBackup(List<Backup> backups, DateTime createdAt)
        {
            var today = ConvertDateTimeTo.DutchTime(createdAt);
            var thisYear = backups
                .Where(backup => ConvertDateTimeTo.DutchTime(backup.CreatedAt).Year == today.Year)
                .ToList();

            if (thisYear.All(backup => backup.Type != BackupType.Yearly))
                return BackupType.Yearly;

            return thisYear.Any(backup => backup.Type != BackupType.Daily &&
                                          ConvertDateTimeTo.DutchTime(backup.CreatedAt).Month == today.Month)
                ? BackupType.Daily
                : BackupType.Monthly;
        }

        /// <summary>
        /// Deletes the files that are older than the retention period of their type (AC-BEH-05_2).
        /// The newest backup always stays, so there is something to restore when making backups keeps failing.
        /// </summary>
        private async Task DeleteExpiredAsync(List<Backup> backups)
        {
            var expired = backups.OrderByDescending(backup => backup.CreatedAt).Skip(1).Where(IsExpired);
            foreach (var backup in expired)
            {
                try
                {
                    File.Delete(Path.Combine(_options.Directory, backup.FilePath));
                    backup.DeletedAt = clock.GetUtcNow().UtcDateTime;
                    logger.LogInformation("Expired backup {File} is deleted.", backup.FilePath);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    // Stays registered, so the next backup tries it again.
                    logger.LogError(ex, "Could not delete expired backup {File}.", backup.FilePath);
                }
            }

            await repository.SaveChangesAsync();
        }

        /// <summary>Compares dates, so a few minutes difference between two runs does not keep a backup a day longer.</summary>
        private bool IsExpired(Backup backup)
        {
            var today = ConvertDateTimeTo.DutchTime(clock.GetUtcNow().UtcDateTime).Date;
            var oldestToKeep = backup.Type switch
            {
                BackupType.Yearly => today.AddYears(-_options.YearlyRetentionYears),
                BackupType.Monthly => today.AddMonths(-_options.MonthlyRetentionMonths),
                _ => today.AddDays(-_options.DailyRetentionDays)
            };
            return ConvertDateTimeTo.DutchTime(backup.CreatedAt).Date < oldestToKeep;
        }

        /// <summary>Reads the time and type from a file name, or returns <c>null</c> when it is not a backup of this service.</summary>
        private static Backup? ParseFileName(string fileName)
        {
            var match = BackupFileName().Match(fileName);
            if (!match.Success || !DateTime.TryParseExact(match.Groups["time"].Value, TimestampFormat,
                    CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var createdAt))
                return null;

            return new Backup
            {
                Type = Enum.Parse<BackupType>(match.Groups["type"].Value, ignoreCase: true),
                CreatedAt = createdAt,
                FilePath = fileName
            };
        }

        [GeneratedRegex(@"^medisharp-(?<time>\d{8}T\d{6}Z)-(?<type>daily|monthly|yearly)\.zip$")]
        private static partial Regex BackupFileName();
    }
}
