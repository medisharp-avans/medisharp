using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Server.Data;

namespace Server.Repositories.Management
{
    /// <inheritdoc cref="IBackupRepository" />
    public class BackupRepository(AppDbContext context, ILogger<BackupRepository> logger)
        : Repository<Backup>(context), IBackupRepository
    {
        // OPENROWSET reads files up to 2 GB. Half of that leaves room for a database that grows during the backup.
        private const long MaxBytesPerFile = 1024L * 1024 * 1024;

        private const int CommandTimeoutSeconds = 3600;

        /// <inheritdoc />
        public Task<List<Backup>> GetActiveAsync(CancellationToken cancellationToken = default) =>
            _dbSet.Where(backup => backup.DeletedAt == null)
                .OrderByDescending(backup => backup.CreatedAt)
                .ToListAsync(cancellationToken);

        /// <inheritdoc />
        /// <remarks>
        /// SQL Server writes a backup to its own disk, which is another container or machine than the API.
        /// The files are therefore read back over the connection, so no shared folder is needed.
        /// </remarks>
        public async Task CopyDatabaseAsync(Func<string, Stream, Task> saveFile, CancellationToken cancellationToken = default)
        {
            await _context.Database.OpenConnectionAsync(cancellationToken);
            try
            {
                var connection = (SqlConnection)_context.Database.GetDbConnection();
                var paths = await GetTemporaryPathsAsync(connection, cancellationToken);
                try
                {
                    var disks = string.Join(", ", paths.Select(path => $"DISK = {Literal(path)}"));

                    // COPY_ONLY: does not disturb other backups, for example those of Dokploy.
                    await using (var backup = CreateCommand(connection,
                        $"BACKUP DATABASE @database TO {disks} WITH COPY_ONLY, FORMAT, CHECKSUM"))
                    {
                        backup.Parameters.AddWithValue("@database", connection.Database);
                        await backup.ExecuteNonQueryAsync(cancellationToken);
                    }

                    await using (var verify = CreateCommand(connection, $"RESTORE VERIFYONLY FROM {disks} WITH CHECKSUM"))
                        await verify.ExecuteNonQueryAsync(cancellationToken);

                    for (var i = 0; i < paths.Count; i++)
                        await ReadFileAsync(connection, paths[i], $"database-{i + 1}.bak", saveFile, cancellationToken);
                }
                finally
                {
                    await DeleteTemporaryFilesAsync(connection, paths);
                }
            }
            finally
            {
                await _context.Database.CloseConnectionAsync();
            }
        }

        /// <summary>
        /// The files on the database server for the copy. The names are the same every time,
        /// so files that stay behind after a crash are overwritten by the next backup.
        /// </summary>
        private static async Task<List<string>> GetTemporaryPathsAsync(SqlConnection connection, CancellationToken cancellationToken)
        {
            await using var command = CreateCommand(connection, """
                SELECT CONVERT(nvarchar(260), COALESCE(SERVERPROPERTY('InstanceDefaultBackupPath'), SERVERPROPERTY('InstanceDefaultDataPath'))),
                       DB_ID(),
                       (SELECT SUM(CONVERT(bigint, FILEPROPERTY(name, 'SpaceUsed'))) * 8192 FROM sys.database_files)
                """);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            await reader.ReadAsync(cancellationToken);

            var directory = reader.GetString(0);
            var separator = directory.Contains('\\') ? '\\' : '/';
            var databaseId = reader.GetInt16(1);
            var fileCount = (int)(reader.GetInt64(2) / MaxBytesPerFile) + 1;

            return Enumerable.Range(1, fileCount)
                .Select(number => $"{directory.TrimEnd(separator)}{separator}medisharp-databackup-{databaseId}-{number}.bak")
                .ToList();
        }

        /// <summary>Streams one file of the database server to <paramref name="saveFile"/> without loading it in memory.</summary>
        private static async Task ReadFileAsync(SqlConnection connection, string path, string name,
            Func<string, Stream, Task> saveFile, CancellationToken cancellationToken)
        {
            await using var command = CreateCommand(connection,
                $"SELECT BulkColumn FROM OPENROWSET(BULK {Literal(path)}, SINGLE_BLOB) AS backup_file");
            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken);
            await reader.ReadAsync(cancellationToken);
            await using var content = reader.GetStream(0);
            await saveFile(name, content);
        }

        /// <summary>Removes the copy from the database server, also when the backup failed or was stopped.</summary>
        private async Task DeleteTemporaryFilesAsync(SqlConnection connection, List<string> paths)
        {
            foreach (var path in paths)
            {
                try
                {
                    await using var command = CreateCommand(connection, $"EXEC master.sys.xp_delete_files {Literal(path)}");
                    await command.ExecuteNonQueryAsync(CancellationToken.None);
                }
                catch (Exception ex) when (ex is SqlException or InvalidOperationException)
                {
                    // Not a reason to reject the backup: the next one overwrites this file.
                    logger.LogWarning(ex, "Could not delete the temporary backup file {Path} on the database server.", path);
                }
            }
        }

        private static SqlCommand CreateCommand(SqlConnection connection, string sql) =>
            new(sql, connection) { CommandTimeout = CommandTimeoutSeconds };

        /// <summary>A SQL string. The statements for files do not accept parameters; the paths come from SQL Server itself.</summary>
        private static string Literal(string value) => $"N'{value.Replace("'", "''")}'";
    }
}
