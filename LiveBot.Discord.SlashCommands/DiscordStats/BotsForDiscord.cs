using Discord.WebSocket;

namespace LiveBot.Discord.SlashCommands.DiscordStats
{
    /// <inheritdoc/>
    public class BotsForDiscord : BaseStats
    {
        public BotsForDiscord(ILogger<BotsForDiscord> logger, IConfiguration configuration, DiscordShardedClient discordClient)
            : base(logger, configuration, discordClient)
        {
            SiteName = "BotsForDiscord";
            ApiConfigName = "BotsForDiscord_API";
            UpdateUrl = "https://discords.com/bots/api/bot/{BotId}/setservers";
            GuildCountFieldName = "server_count";
        }

        /// <inheritdoc/>
        public override bool SetAuthorization(HttpRequestMessage request, string apiKey) =>
            request.Headers.TryAddWithoutValidation("Authorization", apiKey);
    }
}