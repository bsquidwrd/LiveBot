using Discord;
using LiveBot.Discord.SlashCommands.Contracts.Discord;
using MassTransit;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LiveBot.Discord.SlashCommands.Tests;

public class LiveBotDiscordEventHandlersTests
{
    private const string OldIcon = "https://cdn.example.invalid/icons/old.png";
    private const string NewIcon = "https://cdn.example.invalid/icons/new.png";

    private readonly IBus _bus = Substitute.For<IBus>();

    private LiveBotDiscordEventHandlers CreateHandlers() => new(_bus, NullLogger<LiveBotDiscordEventHandlers>.Instance);

    // Discord.Net returns a null IconUrl for a guild without an icon.
    private static IGuild Guild(string name, string? iconUrl)
    {
        var guild = Substitute.For<IGuild>();
        guild.Id.Returns(500ul);
        guild.Name.Returns(name);
        guild.IconUrl.Returns(iconUrl);
        return guild;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OldIcon)]
    public async Task GuildUpdated_publishes_nothing_when_the_name_and_icon_are_unchanged(string? iconUrl)
    {
        await CreateHandlers().GuildUpdated(Guild("Server", iconUrl), Guild("Server", iconUrl));

        Assert.Empty(_bus.ReceivedCalls());
    }

    [Theory]
    [InlineData(null, NewIcon)]
    [InlineData(OldIcon, NewIcon)]
    [InlineData(OldIcon, null)]
    public async Task GuildUpdated_publishes_an_icon_that_was_added_changed_or_removed(string? before, string? after)
    {
        await CreateHandlers().GuildUpdated(Guild("Server", before), Guild("Server", after));

        await _bus.Received(1).Publish(Arg.Is<DiscordGuildUpdate>(m => m.GuildId == 500 && m.GuildName == "Server" && m.IconUrl == after), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(OldIcon)]
    public async Task GuildUpdated_publishes_a_rename(string? iconUrl)
    {
        await CreateHandlers().GuildUpdated(Guild("Old name", iconUrl), Guild("New name", iconUrl));

        await _bus.Received(1).Publish(Arg.Is<DiscordGuildUpdate>(m => m.GuildId == 500 && m.GuildName == "New name" && m.IconUrl == iconUrl), Arg.Any<CancellationToken>());
    }
}
