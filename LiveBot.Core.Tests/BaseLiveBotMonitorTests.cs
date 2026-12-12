using LiveBot.Core.Repository.Base.Monitor;
using LiveBot.Core.Repository.Interfaces.Monitor;
using LiveBot.Core.Repository.Static;

namespace LiveBot.Core.Tests;

public class BaseLiveBotMonitorTests
{
    [Theory]
    [InlineData("https://twitch.tv/streamer", true)]
    [InlineData("twitch.tv/streamer", true)]
    [InlineData("https://trovo.live/streamer", false)]
    [InlineData("not a url", false)]
    public void IsValid_matches_against_the_url_pattern(string url, bool expected)
    {
        var monitor = new FakeMonitor { URLPattern = ServiceUtils.TwitchUrlPattern };

        Assert.Equal(expected, monitor.IsValid(url));
    }

    [Fact]
    public void GetURLRegex_reuses_the_regex_built_for_the_current_pattern()
    {
        var monitor = new FakeMonitor { URLPattern = ServiceUtils.TwitchUrlPattern };

        var first = monitor.GetURLRegex(ServiceUtils.TwitchUrlPattern);
        var second = monitor.GetURLRegex(ServiceUtils.TwitchUrlPattern);

        Assert.Same(first, second);
    }

    [Fact]
    public void GetURLRegex_does_not_cache_a_pattern_other_than_the_url_pattern()
    {
        var monitor = new FakeMonitor { URLPattern = ServiceUtils.TwitchUrlPattern };
        var cached = monitor.GetURLRegex(ServiceUtils.TwitchUrlPattern);

        var other = monitor.GetURLRegex(ServiceUtils.TrovoUrlPattern);

        Assert.Equal(ServiceUtils.TrovoUrlPattern, other.ToString());
        Assert.Same(cached, monitor.GetURLRegex(ServiceUtils.TwitchUrlPattern));
    }

    [Fact]
    public void GetURLRegex_rebuilds_after_the_url_pattern_changes()
    {
        var monitor = new FakeMonitor { URLPattern = ServiceUtils.TwitchUrlPattern };
        monitor.GetURLRegex(ServiceUtils.TwitchUrlPattern);

        monitor.URLPattern = ServiceUtils.TrovoUrlPattern;
        var regex = monitor.GetURLRegex(monitor.URLPattern);

        Assert.Equal(ServiceUtils.TrovoUrlPattern, regex.ToString());
        Assert.Matches(regex, "https://TROVO.live/streamer");
    }

    [Fact]
    public void Monitor_model_ToString_includes_the_service()
    {
        var user = new FakeUser { ServiceType = ServiceEnum.Twitch, Username = "streamer" };
        var game = new FakeGame { ServiceType = ServiceEnum.Trovo, Name = "Chess" };
        var stream = new FakeStream { ServiceType = ServiceEnum.YouTube, Title = "Live now" };

        Assert.Equal("Twitch: streamer", user.ToString());
        Assert.Equal("Trovo: Chess", game.ToString());
        Assert.Equal("YouTube: Live now", stream.ToString());
    }

    private sealed class FakeUser : BaseLiveBotUser
    {
    }

    private sealed class FakeGame : BaseLiveBotGame
    {
    }

    private sealed class FakeStream : BaseLiveBotStream
    {
    }

    private sealed class FakeMonitor : BaseLiveBotMonitor
    {
        public override Task StartAsync(bool IsWatcher = false) => throw new NotSupportedException();

        public override Task<ILiveBotGame> GetGame(string gameId) => throw new NotSupportedException();

        public override Task<ILiveBotStream> GetStream(ILiveBotUser user) => throw new NotSupportedException();

        public override Task<ILiveBotStream> GetStream(string userId) => throw new NotSupportedException();

        public override Task<ILiveBotStream> GetStream_Force(ILiveBotUser user) => throw new NotSupportedException();

        public override Task<ILiveBotUser> GetUserById(string userId) => throw new NotSupportedException();

        public override Task<ILiveBotUser> GetUser(string? username = null, string? userId = null, string? profileURL = null) => throw new NotSupportedException();

        public override bool AddChannel(ILiveBotUser user) => throw new NotSupportedException();

        public override bool RemoveChannel(ILiveBotUser user) => throw new NotSupportedException();
    }
}
