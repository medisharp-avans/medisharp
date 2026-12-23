namespace Server.Services.Interfaces.Management
{
    /// <summary>Makes the daily backup of all data and deletes the expired ones (BEH-05).</summary>
    public interface IBackupService
    {
        /// <summary>
        /// Makes a backup and cleans up when the schedule asks for it. Does nothing when the backup of the day exists,
        /// so it can be called often. A missed backup, for example because the server was down, is made at the next call.
        /// </summary>
        /// <returns>The new backup, or <c>null</c> when none was needed.</returns>
        Task<Backup?> RunScheduleAsync(CancellationToken cancellationToken = default);
    }
}
