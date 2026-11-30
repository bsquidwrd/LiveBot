using LiveBot.Core.Repository.Interfaces;

namespace LiveBot.Discord.SlashCommands
{
    /// <summary>
    /// Hard deletes stream notifications older than the retention window, once at startup and then daily
    /// </summary>
    public class NotificationRetentionService(IUnitOfWorkFactory factory, ILogger<NotificationRetentionService> logger) : BackgroundService
    {
        private static readonly TimeSpan Retention = TimeSpan.FromDays(30);
        private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(Interval);

            try
            {
                do
                {
                    await RemoveExpiredAsync(stoppingToken);
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
        }

        private async Task RemoveExpiredAsync(CancellationToken stoppingToken)
        {
            var cutoff = DateTime.UtcNow - Retention;

            try
            {
                await using var work = factory.Create();
                var deleted = await work.NotificationRepository.RemoveOlderThanAsync(cutoff, stoppingToken);
                logger.LogInformation("Deleted {DeletedCount} stream notifications older than {Cutoff}", deleted, cutoff);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Unable to delete stream notifications older than {Cutoff}, retrying in {Interval}", cutoff, Interval);
            }
        }
    }
}
