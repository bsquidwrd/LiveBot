using System.Reflection;
using LiveBot.Core.Repository.Models.Streams;
using LiveBot.Core.Repository.Static;
using LiveBot.Discord.SlashCommands.Consumers.Streams;

namespace LiveBot.Discord.SlashCommands.Tests;

/// <summary>
/// CopyNotificationValues and HasStoredValuesChanged must cover the same columns, or skipping an UPDATE drops a value.
/// Driving both from reflection makes a newly added column fail here until both are updated.
/// </summary>
public class StreamOnlineConsumerNotificationSyncTests
{
    // Per-send outcome and row identity, which a reused row keeps from its own send rather than taking from the new one.
    private static readonly HashSet<string> NotCopied =
    [
        nameof(StreamNotification.Id),
        nameof(StreamNotification.TimeStamp),
        nameof(StreamNotification.Deleted),
        nameof(StreamNotification.Success),
        nameof(StreamNotification.DiscordMessage_DiscordId),
        nameof(StreamNotification.LogMessage),
    ];

    public static TheoryData<string> CopiedProperties()
    {
        var data = new TheoryData<string>();
        foreach (var property in Properties().Where(p => !NotCopied.Contains(p.Name)))
            data.Add(property.Name);
        return data;
    }

    private static IEnumerable<PropertyInfo> Properties() =>
        typeof(StreamNotification).GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite);

    private static StreamNotification Baseline() => new()
    {
        Id = 1,
        TimeStamp = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
        ServiceType = ServiceEnum.Twitch,
        Success = true,
        Message = "message",
        DiscordMessage_DiscordId = 10,
        LogMessage = "log",
        OfflineAt = null,
        User_SourceID = "u",
        User_Username = "user",
        User_DisplayName = "User",
        User_AvatarURL = "avatar",
        User_ProfileURL = "profile",
        Stream_SourceID = "s",
        Stream_Title = "title",
        Stream_StartTime = new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc),
        Stream_ThumbnailURL = "thumb",
        Stream_StreamURL = "url",
        Game_SourceID = "g",
        Game_Name = "game",
        Game_ThumbnailURL = "box",
        DiscordGuild_DiscordId = 500,
        DiscordGuild_Name = "guild",
        DiscordChannel_DiscordId = 600,
        DiscordChannel_Name = "channel",
        DiscordRole_DiscordId = 700,
        DiscordRole_Name = "role",
    };

    private static object Different(PropertyInfo property, object? current)
    {
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        return type switch
        {
            _ when type == typeof(string) => $"{current}-changed",
            _ when type == typeof(DateTime) => ((DateTime?)current ?? DateTime.UnixEpoch).AddMinutes(1),
            _ when type == typeof(ulong) => ((ulong?)current ?? 0) + 1,
            _ when type == typeof(long) => ((long?)current ?? 0) + 1,
            _ when type == typeof(bool) => !((bool?)current ?? false),
            _ when type == typeof(ServiceEnum) => ServiceEnum.Trovo,
            _ => throw new NotSupportedException($"Add a changed value for {type.Name} ({property.Name})"),
        };
    }

    [Fact]
    public void Identical_notifications_are_unchanged()
    {
        Assert.False(StreamOnlineConsumer.HasStoredValuesChanged(Baseline(), Baseline()));
        Assert.False(StreamOnlineConsumer.HasNotificationChanged(Baseline(), Baseline()));
    }

    [Theory]
    [MemberData(nameof(CopiedProperties))]
    public void A_change_to_a_copied_column_is_detected_and_then_copied(string propertyName)
    {
        var property = typeof(StreamNotification).GetProperty(propertyName)!;
        var existing = Baseline();
        var updated = Baseline();
        property.SetValue(updated, Different(property, property.GetValue(updated)));

        Assert.True(StreamOnlineConsumer.HasStoredValuesChanged(existing, updated), $"{propertyName} change was not detected");

        StreamOnlineConsumer.CopyNotificationValues(existing, updated);

        Assert.Equal(property.GetValue(updated), property.GetValue(existing));
        Assert.False(StreamOnlineConsumer.HasStoredValuesChanged(existing, updated));
    }

    [Fact]
    public void CopyNotificationValues_leaves_the_per_send_columns_alone()
    {
        var existing = Baseline();
        var updated = Baseline();
        foreach (var property in Properties().Where(p => NotCopied.Contains(p.Name)))
            property.SetValue(updated, Different(property, property.GetValue(updated)));

        StreamOnlineConsumer.CopyNotificationValues(existing, updated);

        foreach (var property in Properties().Where(p => NotCopied.Contains(p.Name)))
            Assert.Equal(property.GetValue(Baseline()), property.GetValue(existing));
    }

    [Fact]
    public void A_live_row_becoming_offline_counts_as_a_stored_change_only()
    {
        var existing = Baseline();
        var updated = Baseline();
        updated.OfflineAt = DateTime.UtcNow;

        Assert.True(StreamOnlineConsumer.HasStoredValuesChanged(existing, updated));
        Assert.False(StreamOnlineConsumer.HasNotificationChanged(existing, updated));
    }

    [Fact]
    public void Null_and_empty_strings_are_treated_as_equal()
    {
        var existing = Baseline();
        var updated = Baseline();
        existing.Stream_Title = null!;
        updated.Stream_Title = "";

        Assert.False(StreamOnlineConsumer.HasStoredValuesChanged(existing, updated));
    }
}
