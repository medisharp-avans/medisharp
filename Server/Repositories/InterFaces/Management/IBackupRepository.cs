namespace Server.Repositories.Interfaces.Management
{
    /// <summary>The registered backups, and access to a copy of the database itself (BEH-05).</summary>
    public interface IBackupRepository : IRepository<Backup>
    {
        /// <summary>Returns the backups that are not deleted yet, newest first.</summary>
        Task<List<Backup>> GetActiveAsync(CancellationToken cancellationToken = default);

        /// <summary>
        /// Lets SQL Server make and verify a full copy of the database, and hands over its files one by one.
        /// A large database is split over several files; all of them are needed to restore it.
        /// </summary>
        /// <param name="saveFile">Stores one file, given its name and content.</param>
        /// <param name="cancellationToken">Stops the copy.</param>
        Task CopyDatabaseAsync(Func<string, Stream, Task> saveFile, CancellationToken cancellationToken = default);
    }
}
