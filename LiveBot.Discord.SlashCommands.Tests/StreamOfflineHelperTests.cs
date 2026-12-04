using Discord;
using LiveBot.Core.Repository.Models.Discord;
using LiveBot.Core.Repository.Models.Streams;
using LiveBot.Core.Repository.Static;
using LiveBot.Discord.SlashCommands.Consumers.Streams;

namespace LiveBot.Discord.SlashCommands.Tests;

public class StreamOfflineHelperTests
{
    private static readonly DateTime OfflineAt = new(2026, 12, 1, 20, 30, 0, DateTimeKind.Utc);

    private static StreamSubscription Subscription() => new()
    {
        User = new StreamUser { ServiceType = ServiceEnum.Twitch, SourceID = "1001", Username = "streamer" },
        DiscordGuild = new DiscordGuild { DiscordId = 500 },
        DiscordChannel = new DiscordChannel { DiscordId = 600 },
    };

    private static StreamNotification Matching() => new()
    {
        ServiceType = ServiceEnum.Twitch,
        User_SourceID = "1001",
        DiscordGuild_DiscordId = 500,
        DiscordChannel_DiscordId = 600,
        DiscordMessage_DiscordId = 700,
        Stream_SourceID = "s1",
        Success = true,
    };

    [Fact]
    public void Previous_notification_predicate_matches_a_sent_notification_for_the_same_stream_and_channel()
    {
        var subscription = Subscription();
        var predicate = StreamOfflineHelper.CreatePreviousNotificationPredicate(subscription, subscription.User, "s1").Compile();

        Assert.True(predicate(Matching()));
    }

    public static TheoryData<string, Action<StreamNotification>> NonMatchingChanges => new()
    {
        { "other service", n => n.ServiceType = ServiceEnum.Trovo },
        { "other user", n => n.User_SourceID = "2002" },
        { "other guild", n => n.DiscordGuild_DiscordId = 501 },
        { "other channel", n => n.DiscordChannel_DiscordId = 601 },
        { "no message", n => n.DiscordMessage_DiscordId = null },
        { "other stream", n => n.Stream_SourceID = "s2" },
        { "failed send", n => n.Success = false },
    };

    [Theory]
    [MemberData(nameof(NonMatchingChanges))]
    public void Previous_notification_predicate_rejects_other_notifications(string reason, Action<StreamNotification> change)
    {
        var subscription = Subscription();
        var predicate = StreamOfflineHelper.CreatePreviousNotificationPredicate(subscription, subscription.User, "s1").Compile();
        var notification = Matching();

        change(notification);

        Assert.False(predicate(notification), reason);
    }

    [Fact]
    public void UpdateEmbedWithOfflineStatus_builds_a_new_embed_when_there_is_none()
    {
        var embed = StreamOfflineHelper.UpdateEmbedWithOfflineStatus(null, OfflineAt).Build();

        Assert.Equal(Color.LightGrey, embed.Color);
        var field = Assert.Single(embed.Fields);
        Assert.Equal("Status", field.Name);
        Assert.Equal($"Offline <t:{new DateTimeOffset(OfflineAt).ToUnixTimeSeconds()}:R>", field.Value);
        Assert.False(field.Inline);
    }

    [Fact]
    public void UpdateEmbedWithOfflineStatus_keeps_the_original_content_and_appends_a_status()
    {
        var original = new EmbedBuilder()
            .WithColor(Color.Purple)
            .WithDescription("Speedrun")
            .AddField("Game", "Chess", inline: true)
            .Build();

        var embed = StreamOfflineHelper.UpdateEmbedWithOfflineStatus(original, OfflineAt).Build();

        Assert.Equal(Color.LightGrey, embed.Color);
        Assert.Equal("Speedrun", embed.Description);
        Assert.Equal(new[] { "Game", "Status" }, embed.Fields.Select(f => f.Name));
    }

    [Fact]
    public void UpdateEmbedWithOfflineStatus_replaces_an_existing_status_field_in_place()
    {
        var original = new EmbedBuilder()
            .AddField("status", "Live", inline: true)
            .AddField("Game", "Chess", inline: true)
            .Build();

        var embed = StreamOfflineHelper.UpdateEmbedWithOfflineStatus(original, OfflineAt).Build();

        Assert.Equal(2, embed.Fields.Length);
        Assert.StartsWith("Offline <t:", embed.Fields[0].Value);
        Assert.False(embed.Fields[0].Inline);
        Assert.Equal("Game", embed.Fields[1].Name);
    }

    [Fact]
    public void Log_messages_include_the_identifying_details()
    {
        var user = new StreamUser { Username = "streamer" };

        Assert.Equal("Marked offline at 2026-12-01T20:30:00.0000000Z", StreamOfflineHelper.CreateOfflineLogMessage(OfflineAt));
        Assert.Equal(
            "Removing Stream Subscription for streamer on Twitch because missing permissions in 500 600 - 42",
            StreamOfflineHelper.CreateRemovalReason(user, "Twitch", 500, 600, 42));
    }
}
