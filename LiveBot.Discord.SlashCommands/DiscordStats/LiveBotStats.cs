using Discord.WebSocket;
using LiveBot.Core.Repository.Interfaces;

namespace LiveBot.Discord.SlashCommands.DiscordStats
{
    /// <summary>
    /// Logs the guild and subscription counts every five minutes
    /// </summary>
    public class LiveBotStats(ILogger<LiveBotStats> logger, DiscordShardedClient discordClient, IUnitOfWorkFactory factory) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(Interval);

            try
            {
                // Waits for the first tick so the shards have connected before the guild count is read.
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    await LogStatsAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
            }
        }

        private async Task LogStatsAsync(CancellationToken stoppingToken)
        {
            try
            {
                await using var work = factory.Create();
                logger.LogInformation(
                    "Current Stats: {GuildCount} {SubscriptionCount}",
                    discordClient.Guilds.Count,
                    await work.SubscriptionRepository.LongCountAsync()
                );
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception: ex, message: "Error logging current stats");
            }
        }
    }
}
