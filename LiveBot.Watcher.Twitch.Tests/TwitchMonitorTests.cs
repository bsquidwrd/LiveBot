using LiveBot.Core.Repository.Interfaces;
using LiveBot.Core.Repository.Static;
using LiveBot.Watcher.Twitch.Contracts;
using LiveBot.Watcher.Twitch.Models;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace LiveBot.Watcher.Twitch.Tests;

public class TwitchMonitorTests
{
    private readonly IBus _bus = Substitute.For<IBus>();

    private TwitchMonitor CreateMonitor()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["TwitchClientId"] = "client-id",
                ["TwitchClientSecret"] = "client-secret",
            })
            .Build();

        // The cache is only used once the monitor starts talking to Twitch.
        return new TwitchMonitor(NullLogger<TwitchMonitor>.Instance, Substitute.For<IUnitOfWorkFactory>(), _bus, configuration, cache: null!);
    }

    private static TwitchUser User(string id) =>
        new("https://twitch.tv", ServiceEnum.Twitch, new Core.Repository.Models.Streams.StreamUser { SourceID = id, Username = $"user{id}" });

    [Fact]
    public void Constructor_configures_the_twitch_service()
    {
        var monitor = CreateMonitor();

        Assert.Equal(ServiceEnum.Twitch, monitor.ServiceType);
        Assert.Equal("https://twitch.tv", monitor.BaseURL);
        Assert.Equal(ServiceUtils.TwitchUrlPattern, monitor.URLPattern);
        Assert.Equal("client-id", monitor.ClientId);
        Assert.Equal("client-secret", monitor.ClientSecret);
        Assert.True(monitor.IsEnabled);
        Assert.False(monitor.IsWatcher);
        Assert.Null(monitor.AuthExpiresAt);
        Assert.Null(monitor.MonitorStartedAt);
        Assert.Equal(0, monitor.ConsecutiveAuthFailures);
    }

    [Theory]
    [InlineData("https://twitch.tv/streamer", true)]
    [InlineData("https://www.twitch.tv/streamer", true)]
    [InlineData("https://youtube.com/@streamer", false)]
    public void IsValid_accepts_only_twitch_urls(string url, bool expected)
    {
        Assert.Equal(expected, CreateMonitor().IsValid(url));
    }

    [Fact]
    public void AddChannel_and_RemoveChannel_maintain_the_monitored_channels()
    {
        var monitor = CreateMonitor();
        // StartAsync seeds the list from the database before anything can add to it.
        monitor.Monitor.SetChannelsById(["0"]);

        Assert.True(monitor.AddChannel(User("1")));
        Assert.True(monitor.AddChannel(User("2")));
        Assert.True(monitor.AddChannel(User("1")));
        Assert.Equal(new[] { "0", "1", "2" }, monitor.Monitor.ChannelsToMonitor);

        Assert.True(monitor.RemoveChannel(User("1")));
        Assert.True(monitor.RemoveChannel(User("3")));
        Assert.Equal(new[] { "0", "2" }, monitor.Monitor.ChannelsToMonitor);
    }

    [Fact]
    public async Task PublishStreamOnline_reports_whether_the_message_was_published()
    {
        var monitor = CreateMonitor();
        var stream = new TwitchStream("https://twitch.tv", ServiceEnum.Twitch);

        Assert.True(await monitor.PublishStreamOnline(stream));
        await _bus.Received(1).Publish(Arg.Is<TwitchStreamOnline>(m => m.Stream == stream), Arg.Any<CancellationToken>());

        _bus.Publish(Arg.Any<TwitchStreamOnline>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("broker down"));
        Assert.False(await monitor.PublishStreamOnline(stream));
    }

    [Fact]
    public async Task PublishStreamUpdate_reports_whether_the_message_was_published()
    {
        var monitor = CreateMonitor();
        var stream = new TwitchStream("https://twitch.tv", ServiceEnum.Twitch);

        Assert.True(await monitor.PublishStreamUpdate(stream));

        _bus.Publish(Arg.Any<TwitchStreamUpdate>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("broker down"));
        Assert.False(await monitor.PublishStreamUpdate(stream));
    }

    [Fact]
    public async Task PublishStreamOffline_swallows_publish_failures()
    {
        var monitor = CreateMonitor();
        var stream = new TwitchStream("https://twitch.tv", ServiceEnum.Twitch);
        _bus.Publish(Arg.Any<TwitchStreamOffline>(), Arg.Any<CancellationToken>()).ThrowsAsync(new InvalidOperationException("broker down"));

        await monitor.PublishStreamOffline(stream);

        await _bus.Received(1).Publish(Arg.Is<TwitchStreamOffline>(m => m.Stream == stream), Arg.Any<CancellationToken>());
    }
}
