using Server.Services.Interfaces.Claims;
using Server.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Server.Data;
using Server.Services.Interfaces;

namespace Server.Services
{
    /// <summary>
    /// Background worker service that periodically synchronizes external iCal/ICS calendars
    /// for all connected specialists into the local database.
    /// </summary>
    /// <param name="scopeFactory">Factory used to create scoped service providers for resolving EF Core and scoped services.</param>
    /// <param name="logger">Logger used to record synchronization warnings and unexpected background errors.</param>
    /// <param name="syncInterval">Interval used to determine the consistent times the database has to be resynced. On default its 15 minutes</param>
    public class CalendarBackgroundWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<CalendarBackgroundWorker> logger,
        TimeSpan? syncInterval = null) : BackgroundService
    {
        private readonly TimeSpan _interval = syncInterval ?? TimeSpan.FromMinutes(15);

        /// <summary>
        /// Executes the periodic synchronization loop every 15 minutes until the application shuts down.
        /// </summary>
        /// <param name="stoppingToken">Triggered when the application host is performing a graceful shutdown.</param>
        /// <returns>A <see cref="Task"/> representing the lifetime of the background operation.</returns>
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Run the synchronization cycle at a fixed 15-minute interval.
            using var timer = new PeriodicTimer(_interval);

            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    // Create a new DI scope per cycle because AppDbContext and IAgendaService are registered as scoped services.
                    using var scope = scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var syncService = scope.ServiceProvider.GetRequiredService<IAgendaService>();

                    var connections = await db.Specialists
                        .Where(s => s.EncryptedIcalUrl != null)
                        .ToListAsync(stoppingToken);

                    foreach (var conn in connections)
                    {
                        try
                        {
                            await syncService.SyncUserEventsAsync(conn);
                        }
                        catch (Exception ex)
                        {
                            // Log per-specialist failures (e.g., revoked or unreachable iCal URL) without interrupting other specialists.
                            logger.LogWarning(ex, "Agenda-sync mislukt voor specialist {SpecialistId}", conn.Id);
                        }
                    }
                }
                catch (Exception ex)
                {
                    // Catch unexpected cycle-level errors (e.g., transient database outages) so the host does not terminate.
                    logger.LogError(ex, "Onverwachte fout in CalendarBackgroundWorker.");
                }
            }
        }
    }

    /// <summary>
    /// Background worker that regularly sends the submitted claim lines without an answer to the insurer
    /// Submitting a batch only marks the lines as sent, so a user
    /// never waits for the insurer and lines are sent again when the insurer was down.
    /// </summary>
    public class InsurerBackgroundWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<InsurerOptions> options,
        ILogger<InsurerBackgroundWorker> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.PollIntervalSeconds));

            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    // New scope per cycle: the DbContext and the repositories are scoped.
                    using var scope = scopeFactory.CreateScope();
                    var processing = scope.ServiceProvider.GetRequiredService<IClaimProcessingService>();

                    var answered = await processing.ProcessAwaitingLinesAsync(stoppingToken);
                    if (answered > 0)
                        logger.LogInformation("The insurer answered {Count} claim lines.", answered);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // Keep the worker alive, for example during a short database outage.
                    logger.LogError(ex, "Unexpected error while sending claim lines to the insurer.");
                }
            }
        }
    }

    /// <summary>
    /// Background worker that regularly asks the backup schedule whether a new backup is needed (BEH-05).
    /// It checks right after the start and then often, so a missed or failed backup is made up for quickly.
    /// </summary>
    public class BackupBackgroundWorker(
        IServiceScopeFactory scopeFactory,
        ILogger<BackupBackgroundWorker> logger) : BackgroundService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(15);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(CheckInterval);

            do
            {
                try
                {
                    // New scope per cycle: the DbContext and the repositories are scoped.
                    using var scope = scopeFactory.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<IBackupService>().RunScheduleAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // Keep the worker alive, for example when the database is down or the disk is full.
                    logger.LogError(ex, "The backup failed. The next attempt is in {Minutes} minutes.", CheckInterval.TotalMinutes);
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
