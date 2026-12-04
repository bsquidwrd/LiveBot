using Discord;
using LiveBot.Core.Repository.Base.Monitor;
using LiveBot.Core.Repository.Static;
using NSubstitute;

namespace LiveBot.Discord.SlashCommands.Tests;

internal sealed class TestUser : BaseLiveBotUser
{
    public TestUser(string displayName = "Streamer") : base("https://twitch.tv", ServiceEnum.Twitch)
    {
        Id = "1001";
        Username = displayName.ToLowerInvariant();
        DisplayName = displayName;
        AvatarURL = "https://example.invalid/avatar.png";
        ProfileURL = $"https://twitch.tv/{Username}";
    }
}

internal sealed class TestGame : BaseLiveBotGame
{
    public TestGame(string name = "Chess") : base("https://twitch.tv", ServiceEnum.Twitch)
    {
        Id = "2001";
        Name = name;
        ThumbnailURL = "";
    }
}

internal sealed class TestStream : BaseLiveBotStream
{
    public TestStream(string title = "Playing a game", TestUser? user = null, TestGame? game = null) : base("https://twitch.tv", ServiceEnum.Twitch)
    {
        User = user ?? new TestUser();
        Game = game ?? new TestGame();
        UserId = User.Id;
        GameId = Game.Id;
        Id = "3001";
        Title = title;
        StartTime = new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc);
        ThumbnailURL = "";
        StreamURL = User.ProfileURL;
    }
}

internal static class Roles
{
    public static IRole Create(string name, ulong id = 1)
    {
        var role = Substitute.For<IRole>();
        role.Id.Returns(id);
        role.Name.Returns(name);
        role.Mention.Returns($"<@&{id}>");
        return role;
    }
}
