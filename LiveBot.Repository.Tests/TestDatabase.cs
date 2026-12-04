using LiveBot.Core.Repository.Models.Discord;
using LiveBot.Core.Repository.Models.Streams;
using LiveBot.Core.Repository.Static;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace LiveBot.Repository.Tests;

/// <summary>
/// An in-memory SQLite database shared by every context created from it. SQLite rather than the EF InMemory
/// provider because the repositories use ExecuteDeleteAsync and transactions, which InMemory does not support.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<LiveBotDBContext> _options;

    public TestDatabase()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        // Matches production, where navigation properties lazy load.
        _options = new DbContextOptionsBuilder<LiveBotDBContext>()
            .UseLazyLoadingProxies()
            .UseSqlite(_connection)
            .Options;

        using var context = CreateContext();
        context.Database.EnsureCreated();
    }

    public LiveBotDBContext CreateContext() => new(_options);

    public UnitOfWork CreateWork() => new(CreateContext());

    public async Task<T> SeedAsync<T>(T entity) where T : class
    {
        await using var context = CreateContext();
        context.Add(entity);
        await context.SaveChangesAsync();
        return entity;
    }

    public async Task<StreamSubscription> SeedSubscriptionAsync(
        string sourceId = "1001",
        ServiceEnum serviceType = ServiceEnum.Twitch,
        bool deleted = false,
        params ulong[] roleIds)
    {
        await using var context = CreateContext();

        var user = await context.StreamUser.FirstOrDefaultAsync(u => u.SourceID == sourceId && u.ServiceType == serviceType)
            ?? new StreamUser
            {
                ServiceType = serviceType,
                SourceID = sourceId,
                Username = $"user{sourceId}",
                DisplayName = $"User{sourceId}",
            };
        var guild = new DiscordGuild { DiscordId = 500, Name = "Guild" };
        var channel = new DiscordChannel { DiscordId = 600, Name = "alerts", DiscordGuild = guild };
        var subscription = new StreamSubscription
        {
            User = user,
            DiscordGuild = guild,
            DiscordChannel = channel,
            Deleted = deleted,
            RolesToMention = roleIds.Select(id => new RoleToMention { DiscordRoleId = id }).ToList(),
        };

        context.StreamSubscription.Add(subscription);
        await context.SaveChangesAsync();
        return subscription;
    }

    public void Dispose() => _connection.Dispose();
}
