using Discord;
using LiveBot.Core.Repository.Models.Discord;
using LiveBot.Core.Repository.Models.Streams;
using LiveBot.Core.Repository.Static;
using LiveBot.Discord.SlashCommands.Helpers;

namespace LiveBot.Discord.SlashCommands.Tests;

public class NotificationHelpersTests
{
    private readonly TestStream _stream = new();

    private string Format(string? message, params IRole[] roles) =>
        NotificationHelpers.FormatNotificationMessage(message, roles, _stream, _stream.User, _stream.Game);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FormatNotificationMessage_falls_back_to_the_default_message(string? message)
    {
        Assert.Equal("Streamer is live and playing Chess! <https://twitch.tv/streamer>", Format(message));
    }

    [Fact]
    public void FormatNotificationMessage_replaces_every_placeholder_ignoring_case()
    {
        var result = Format("{NAME}|{username}|{Game}|{title}|{Url}|{ROLE}", Roles.Create("Fans", 9));

        Assert.Equal("Streamer|Streamer|Chess|Playing a game|<https://twitch.tv/streamer>|<@&9>", result);
    }

    [Fact]
    public void FormatNotificationMessage_sorts_roles_by_name_and_keeps_everyone_and_here_literal()
    {
        var result = Format("{role}", Roles.Create("Zebras", 3), Roles.Create("@here", 2), Roles.Create("@everyone", 1), Roles.Create("Apes", 4));

        Assert.Equal("@everyone @here <@&4> <@&3>", result);
    }

    [Fact]
    public void FormatNotificationMessage_ignores_roles_without_a_name()
    {
        var result = Format("{role} hi", Roles.Create("", 1), Roles.Create("Fans", 2), Roles.Create("  ", 3));

        Assert.Equal("<@&2> hi", result);
    }

    [Fact]
    public void FormatNotificationMessage_trims_the_gap_left_by_an_empty_role()
    {
        Assert.Equal("Streamer is live", Format("{role} {name} is live", Roles.Create("", 1)));
    }

    [Fact]
    public void FormatNotificationMessage_escapes_discord_markdown_in_user_supplied_values()
    {
        var stream = new TestStream(title: "**bold** move", user: new TestUser("some_streamer"), game: new TestGame("Hack*Slash"));

        var result = NotificationHelpers.FormatNotificationMessage("{name} {game} {title}", [], stream, stream.User, stream.Game);

        Assert.Equal(@"some\_streamer Hack\*Slash \*\*bold\*\* move", result);
    }

    [Fact]
    public void GetGuildDefaultMessage_uses_the_configured_message()
    {
        var guild = new DiscordGuild { Config = new DiscordGuildConfig { Message = "{name} is here" } };

        Assert.Equal("{name} is here", NotificationHelpers.GetGuildDefaultMessage(guild));
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, null)]
    [InlineData(true, " ")]
    public void GetGuildDefaultMessage_falls_back_to_the_default(bool hasConfig, string? message)
    {
        var guild = new DiscordGuild { Config = hasConfig ? new DiscordGuildConfig { Message = message! } : null! };

        Assert.Equal(Defaults.NotificationMessage, NotificationHelpers.GetGuildDefaultMessage(guild));
        Assert.Equal(Defaults.NotificationMessage, NotificationHelpers.GetGuildDefaultMessage(null));
    }

    [Fact]
    public void GetNotificationMessage_prefers_the_subscription_message()
    {
        var subscription = new StreamSubscription
        {
            Message = "{name} via subscription",
            DiscordGuild = new DiscordGuild { Config = new DiscordGuildConfig { Message = "{name} via guild" } },
        };

        Assert.Equal("Streamer via subscription", NotificationHelpers.GetNotificationMessage(null!, _stream, subscription));
    }

    [Fact]
    public void GetNotificationMessage_falls_back_to_the_guild_message_and_uses_override_user_and_game()
    {
        var subscription = new StreamSubscription
        {
            Message = "",
            DiscordGuild = new DiscordGuild { Config = new DiscordGuildConfig { Message = "{name} plays {game}" } },
        };

        var result = NotificationHelpers.GetNotificationMessage(null!, _stream, subscription, new TestUser("Override"), new TestGame("Go"));

        Assert.Equal("Override plays Go", result);
    }

    [Fact]
    public void GetNotificationMessage_for_a_guild_config_uses_its_message()
    {
        var config = new DiscordGuildConfig { Message = "{title}!", MentionRoleDiscordId = 5 };

        Assert.Equal("Playing a game!", NotificationHelpers.GetNotificationMessage(null!, _stream, config, _stream.User, _stream.Game));
    }

    [Fact]
    public void GetStreamEmbed_describes_the_stream()
    {
        var stream = new TestStream(title: "Speed_run");

        var embed = NotificationHelpers.GetStreamEmbed(stream, stream.User, stream.Game);

        Assert.Equal(new Color(ServiceEnum.Twitch.GetAlertColor()), embed.Color);
        Assert.Equal(@"Speed\_run", embed.Description);
        Assert.Equal("https://twitch.tv/streamer", embed.Url);
        Assert.Equal("Streamer", embed.Author?.Name);
        Assert.Equal("https://twitch.tv/streamer", embed.Author?.Url);
        Assert.Equal("https://example.invalid/avatar.png", embed.Thumbnail?.Url);
        Assert.Equal(new DateTimeOffset(stream.StartTime), embed.Timestamp);
        Assert.Equal("Stream start time", embed.Footer?.Text);
        Assert.Collection(embed.Fields,
            game => Assert.Equal(("Game", "Chess", true), (game.Name, game.Value, game.Inline)),
            url => Assert.Equal(("Stream", "https://twitch.tv/streamer", true), (url.Name, url.Value, url.Inline)));
    }
}
