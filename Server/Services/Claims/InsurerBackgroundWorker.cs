using Microsoft.Extensions.Options;
using Server.Configuration;
using Server.Services.InterFaces;
using Server.Services.InterFaces.Claims;

namespace Server.Services.Claims
{
    /// <summary>
    /// Background worker that regularly sends the submitted claim lines without an answer to the insurer
    /// (see <see cref="IClaimProcessingService"/>). Submitting a batch only marks the lines as sent, so a user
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
}
