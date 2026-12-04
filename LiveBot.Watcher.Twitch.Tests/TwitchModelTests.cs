using LiveBot.Core.Repository.Models.Streams;
using LiveBot.Core.Repository.Static;
using LiveBot.Watcher.Twitch.Models;
using Newtonsoft.Json;
using TwitchLib.Api.Auth;
using TwitchLib.Api.Helix.Models.Games;
using TwitchLib.Api.Helix.Models.Users.GetUsers;
using HelixStream = TwitchLib.Api.Helix.Models.Streams.GetStreams.Stream;

namespace LiveBot.Watcher.Twitch.Tests;

public class TwitchModelTests
{
    private const string BaseUrl = "https://twitch.tv";

    // Helix models only have non-public setters, so they are built the same way the API client builds them.
    internal static T FromJson<T>(string json) => JsonConvert.DeserializeObject<T>(json)!;

    internal static User HelixUser() => FromJson<User>("""
        {"id":"1001","login":"streamer","display_name":"Streamer","profile_image_url":"https://example.invalid/avatar.png"}
        """);

    [Fact]
    public void TwitchUser_from_helix_builds_the_profile_url_from_the_login()
    {
        var user = new TwitchUser(BaseUrl, ServiceEnum.Twitch, HelixUser());

        Assert.Equal("1001", user.Id);
        Assert.Equal("streamer", user.Username);
        Assert.Equal("Streamer", user.DisplayName);
        Assert.Equal("https://example.invalid/avatar.png", user.AvatarURL);
        Assert.Equal("https://twitch.tv/streamer", user.ProfileURL);
        Assert.Equal(ServiceEnum.Twitch, user.ServiceType);
    }

    [Fact]
    public void TwitchUser_from_a_stored_user_keeps_its_values()
    {
        var stored = new StreamUser
        {
            SourceID = "1001",
            Username = "streamer",
            DisplayName = "Streamer",
            AvatarURL = "https://example.invalid/avatar.png",
            ProfileURL = "https://twitch.tv/streamer",
        };

        var user = new TwitchUser(BaseUrl, ServiceEnum.Twitch, stored);

        Assert.Equal(("1001", "streamer", "Streamer", "https://example.invalid/avatar.png", "https://twitch.tv/streamer"),
            (user.Id, user.Username, user.DisplayName, user.AvatarURL, user.ProfileURL));
    }

    [Fact]
    public void TwitchGame_from_helix_copies_the_game()
    {
        var game = new TwitchGame(BaseUrl, ServiceEnum.Twitch, FromJson<Game>("""{"id":"2001","name":"Chess","box_art_url":"https://example.invalid/box.png"}"""));

        Assert.Equal(("2001", "Chess", "https://example.invalid/box.png"), (game.Id, game.Name, game.ThumbnailURL));
    }

    [Fact]
    public void TwitchGame_from_helix_without_a_game_is_not_set()
    {
        var missing = new TwitchGame(BaseUrl, ServiceEnum.Twitch, (Game?)null);
        var blankId = new TwitchGame(BaseUrl, ServiceEnum.Twitch, FromJson<Game>("""{"id":"","name":"Ignored"}"""));

        Assert.All(new[] { missing, blankId }, game => Assert.Equal(("0", "[Not Set]", ""), (game.Id, game.Name, game.ThumbnailURL)));
    }

    [Fact]
    public void TwitchGame_from_a_stored_game_copies_it_or_is_not_set()
    {
        var stored = new TwitchGame(BaseUrl, ServiceEnum.Twitch, new StreamGame { SourceId = "2001", Name = "Chess", ThumbnailURL = "box" });
        var missing = new TwitchGame(BaseUrl, ServiceEnum.Twitch, (StreamGame?)null);

        Assert.Equal(("2001", "Chess", "box"), (stored.Id, stored.Name, stored.ThumbnailURL));
        Assert.Equal(("0", "[Not Set]", ""), (missing.Id, missing.Name, missing.ThumbnailURL));
    }

    [Fact]
    public void TwitchStream_from_helix_links_the_user_and_game()
    {
        var helix = FromJson<HelixStream>("""
            {"id":"3001","user_id":"1001","game_id":"2001","title":"Speedrun","started_at":"2026-12-01T18:00:00Z","thumbnail_url":"https://example.invalid/thumb.png"}
            """);
        var user = new TwitchUser(BaseUrl, ServiceEnum.Twitch, HelixUser());
        var game = new TwitchGame(BaseUrl, ServiceEnum.Twitch, new StreamGame { SourceId = "2001", Name = "Chess" });

        var stream = new TwitchStream(BaseUrl, ServiceEnum.Twitch, helix, user, game);

        Assert.Equal("3001", stream.Id);
        Assert.Equal("Speedrun", stream.Title);
        Assert.Equal(new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc), stream.StartTime.ToUniversalTime());
        Assert.Equal("https://example.invalid/thumb.png", stream.ThumbnailURL);
        Assert.Same(user, stream.User);
        Assert.Equal("1001", stream.UserId);
        Assert.Same(game, stream.Game);
        Assert.Equal("2001", stream.GameId);
        Assert.Equal("https://twitch.tv/streamer", stream.StreamURL);
    }

    [Fact]
    public void TwitchAuth_from_a_refresh_response_expires_after_its_lifetime()
    {
        var response = FromJson<RefreshResponse>("""{"access_token":"access","refresh_token":"refresh","expires_in":3600}""");
        var before = DateTime.UtcNow;

        var auth = new TwitchAuth(ServiceEnum.Twitch, "client", response);

        Assert.Equal(("client", "access", "refresh"), (auth.ClientId, auth.AccessToken, auth.RefreshToken));
        Assert.False(auth.Expired);
        Assert.InRange(auth.ExpiresAt, before.AddSeconds(3600), DateTime.UtcNow.AddSeconds(3600));
    }
}
