using LiveBot.Core.Repository.Base.Monitor;
using LiveBot.Core.Repository.Interfaces.Monitor;
using LiveBot.Core.Repository.Models.Streams;
using LiveBot.Core.Repository.Static;
using Microsoft.EntityFrameworkCore;

namespace LiveBot.Repository.Tests;

public class NotificationRepositoryTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    private Task<StreamNotification> SeedNotificationAsync(DateTime timeStamp, bool deleted = false) =>
        _db.SeedAsync(new StreamNotification
        {
            ServiceType = ServiceEnum.Twitch,
            TimeStamp = timeStamp,
            Deleted = deleted,
            User_SourceID = "1",
            Stream_SourceID = "s1",
        });

    [Fact]
    public async Task RemoveOlderThanAsync_deletes_only_rows_before_the_cutoff()
    {
        var cutoff = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc);
        await SeedNotificationAsync(cutoff.AddDays(-40));
        await SeedNotificationAsync(cutoff.AddSeconds(-1), deleted: true);
        var atCutoff = await SeedNotificationAsync(cutoff);
        var newer = await SeedNotificationAsync(cutoff.AddDays(1));

        await using var work = _db.CreateWork();
        var removed = await work.NotificationRepository.RemoveOlderThanAsync(cutoff);

        Assert.Equal(2, removed);
        var remaining = await work.GetContext().StreamNotification.Select(n => n.Id).OrderBy(id => id).ToListAsync();
        Assert.Equal(new[] { atCutoff.Id, newer.Id }, remaining);
    }

    [Fact]
    public async Task RemoveOlderThanAsync_returns_zero_when_nothing_is_old_enough()
    {
        await SeedNotificationAsync(DateTime.UtcNow);
        await using var work = _db.CreateWork();

        Assert.Equal(0, await work.NotificationRepository.RemoveOlderThanAsync(DateTime.UtcNow.AddDays(-30)));
    }
}

public class RoleToMentionRepositoryTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task RemoveRangeAsync_deletes_only_the_given_ids()
    {
        var subscription = await _db.SeedSubscriptionAsync(roleIds: [10, 20, 30]);
        var roles = subscription.RolesToMention.ToDictionary(r => r.DiscordRoleId, r => r.Id);

        await using var work = _db.CreateWork();
        await work.RoleToMentionRepository.RemoveRangeAsync([roles[10], roles[30]]);

        var remaining = await work.GetContext().RoleToMention.Select(r => r.DiscordRoleId).ToListAsync();
        Assert.Equal(new ulong[] { 20 }, remaining);
    }

    [Fact]
    public async Task RemoveRangeAsync_with_no_ids_is_a_no_op()
    {
        await _db.SeedSubscriptionAsync(roleIds: [10]);
        await using var work = _db.CreateWork();

        await work.RoleToMentionRepository.RemoveRangeAsync([]);

        Assert.Equal(1, await work.GetContext().RoleToMention.CountAsync());
    }

    [Fact]
    public async Task RemoveRangeAsync_detaches_tracked_instances_so_a_later_save_succeeds()
    {
        var subscription = await _db.SeedSubscriptionAsync(roleIds: [10, 20]);
        await using var work = _db.CreateWork();
        var context = work.GetContext();
        var tracked = await work.RoleToMentionRepository.FindAsync(r => r.DiscordRoleId == 10);
        var role = Assert.Single(tracked);
        role.DiscordRoleId = 11;

        await work.RoleToMentionRepository.RemoveRangeAsync([role.Id]);

        Assert.Equal(EntityState.Detached, context.Entry(role).State);
        await context.SaveChangesAsync();
    }
}

public class SubscriptionRepositoryTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task GetMonitoredSourceIdsAsync_returns_distinct_ids_for_active_subscriptions_of_the_service()
    {
        await _db.SeedSubscriptionAsync(sourceId: "1");
        await _db.SeedSubscriptionAsync(sourceId: "1");
        await _db.SeedSubscriptionAsync(sourceId: "2");
        await _db.SeedSubscriptionAsync(sourceId: "3", deleted: true);
        await _db.SeedSubscriptionAsync(sourceId: "4", serviceType: ServiceEnum.Trovo);
        await using var work = _db.CreateWork();

        var ids = await work.SubscriptionRepository.GetMonitoredSourceIdsAsync(ServiceEnum.Twitch);

        Assert.Equal(new[] { "1", "2" }, ids.Order());
    }

    [Fact]
    public async Task GetForUserWithRolesAsync_returns_the_users_active_subscriptions_with_roles_loaded()
    {
        var first = await _db.SeedSubscriptionAsync(sourceId: "1", roleIds: [10, 20]);
        await _db.SeedSubscriptionAsync(sourceId: "1", deleted: true);
        await _db.SeedSubscriptionAsync(sourceId: "2", roleIds: [30]);
        await using var work = _db.CreateWork();
        var context = work.GetContext();
        var user = await context.StreamUser.SingleAsync(u => u.SourceID == "1");

        var subscriptions = await work.SubscriptionRepository.GetForUserWithRolesAsync(user);

        var subscription = Assert.Single(subscriptions);
        Assert.Equal(first.Id, subscription.Id);
        Assert.True(context.Entry(subscription).Collection(s => s.RolesToMention).IsLoaded);
        Assert.Equal(new ulong[] { 10, 20 }, subscription.RolesToMention.Select(r => r.DiscordRoleId).Order());
        Assert.True(context.Entry(subscription.DiscordGuild).Reference(g => g.Config).IsLoaded);
    }

    [Fact]
    public async Task RemoveWithRolesAsync_deletes_the_subscription_and_its_roles_only()
    {
        var removed = await _db.SeedSubscriptionAsync(sourceId: "1", roleIds: [10, 20]);
        var kept = await _db.SeedSubscriptionAsync(sourceId: "2", roleIds: [30]);
        await using var work = _db.CreateWork();
        var context = work.GetContext();

        await work.SubscriptionRepository.RemoveWithRolesAsync(removed.Id);

        Assert.Equal(new[] { kept.Id }, await context.StreamSubscription.Select(s => s.Id).ToListAsync());
        Assert.Equal(new ulong[] { 30 }, await context.RoleToMention.Select(r => r.DiscordRoleId).ToListAsync());
    }

    [Fact]
    public async Task RemoveWithRolesAsync_detaches_tracked_rows_so_a_later_save_succeeds()
    {
        var seeded = await _db.SeedSubscriptionAsync(sourceId: "1", roleIds: [10]);
        await using var work = _db.CreateWork();
        var context = work.GetContext();
        var subscription = Assert.Single(await work.SubscriptionRepository.GetForUserWithRolesAsync(
            await context.StreamUser.SingleAsync(u => u.SourceID == "1")));
        var role = subscription.RolesToMention.Single();
        subscription.Message = "edited after load";

        await work.SubscriptionRepository.RemoveWithRolesAsync(seeded.Id);

        Assert.Equal(EntityState.Detached, context.Entry(subscription).State);
        Assert.Equal(EntityState.Detached, context.Entry(role).State);
        await context.SaveChangesAsync();
    }
}

public class UserRepositoryTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    private Task<StreamUser> SeedUserAsync(string sourceId, ServiceEnum serviceType = ServiceEnum.Twitch, bool deleted = false) =>
        _db.SeedAsync(new StreamUser
        {
            ServiceType = serviceType,
            SourceID = sourceId,
            Username = "old",
            DisplayName = "Old",
            AvatarURL = "https://example.invalid/old.png",
            ProfileURL = "https://twitch.tv/old",
            Deleted = deleted,
        });

    private static ProfileUser Profile(string id, string username) => new()
    {
        Id = id,
        Username = username,
        DisplayName = username.ToUpperInvariant(),
        AvatarURL = $"https://example.invalid/{username}.png",
        ProfileURL = $"https://twitch.tv/{username}",
    };

    [Fact]
    public async Task UpdateProfilesAsync_copies_profile_fields_onto_matching_users()
    {
        var user = await SeedUserAsync("1");
        await using var work = _db.CreateWork();

        await work.UserRepository.UpdateProfilesAsync(ServiceEnum.Twitch, [Profile("1", "renamed")]);

        await using var verify = _db.CreateWork();
        var stored = await verify.UserRepository.GetAsync(user.Id);
        Assert.Equal("renamed", stored.Username);
        Assert.Equal("RENAMED", stored.DisplayName);
        Assert.Equal("https://example.invalid/renamed.png", stored.AvatarURL);
        Assert.Equal("https://twitch.tv/renamed", stored.ProfileURL);
    }

    [Fact]
    public async Task UpdateProfilesAsync_skips_other_services_deleted_users_and_unknown_ids()
    {
        var trovo = await SeedUserAsync("1", serviceType: ServiceEnum.Trovo);
        var deleted = await SeedUserAsync("2", deleted: true);
        await using var work = _db.CreateWork();

        await work.UserRepository.UpdateProfilesAsync(ServiceEnum.Twitch, [Profile("1", "a"), Profile("2", "b"), Profile("3", "c")]);

        await using var verify = _db.CreateWork();
        Assert.Equal("old", (await verify.UserRepository.GetAsync(trovo.Id)).Username);
        Assert.Equal("old", (await verify.UserRepository.GetAsync(deleted.Id)).Username);
        Assert.Equal(2, await verify.GetContext().StreamUser.CountAsync());
    }

    [Fact]
    public async Task UpdateProfilesAsync_uses_the_last_profile_when_an_id_repeats()
    {
        var user = await SeedUserAsync("1");
        await using var work = _db.CreateWork();

        await work.UserRepository.UpdateProfilesAsync(ServiceEnum.Twitch, [Profile("1", "first"), Profile("1", "last")]);

        await using var verify = _db.CreateWork();
        Assert.Equal("last", (await verify.UserRepository.GetAsync(user.Id)).Username);
    }

    [Fact]
    public async Task UpdateProfilesAsync_clears_the_change_tracker()
    {
        await SeedUserAsync("1");
        await using var work = _db.CreateWork();

        await work.UserRepository.UpdateProfilesAsync(ServiceEnum.Twitch, [Profile("1", "renamed")]);

        Assert.Empty(work.GetContext().ChangeTracker.Entries());
    }

    private sealed class ProfileUser : BaseLiveBotUser, ILiveBotUser
    {
        public ProfileUser() : base("https://twitch.tv", ServiceEnum.Twitch)
        {
        }
    }
}
