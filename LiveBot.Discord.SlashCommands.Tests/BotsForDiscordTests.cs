using Discord.WebSocket;
using LiveBot.Discord.SlashCommands.DiscordStats;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace LiveBot.Discord.SlashCommands.Tests;

public class BotsForDiscordTests
{
    // https://docs.discords.com/discords.com-bots/updating-server-count
    [Fact]
    public void Posts_the_server_count_to_the_documented_address()
    {
        using var client = new DiscordShardedClient();
        var stats = new BotsForDiscord(NullLogger<BotsForDiscord>.Instance, new ConfigurationBuilder().Build(), client);

        Assert.Equal("https://discords.com/bots/api/bot/{BotId}/setservers", stats.UpdateUrl);
    }
}
