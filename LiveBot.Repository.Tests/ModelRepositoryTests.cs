using LiveBot.Core.Repository.Models.Streams;
using LiveBot.Core.Repository.Static;

namespace LiveBot.Repository.Tests;

public class ModelRepositoryTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    private Task<StreamGame> SeedGameAsync(string sourceId, bool deleted = false, ServiceEnum serviceType = ServiceEnum.Twitch) =>
        _db.SeedAsync(new StreamGame
        {
            ServiceType = serviceType,
            SourceId = sourceId,
            Name = $"Game {sourceId}",
            ThumbnailURL = "",
            Deleted = deleted,
        });

    [Fact]
    public async Task AddAsync_assigns_an_id_that_GetAsync_can_find()
    {
        await using var work = _db.CreateWork();
        var game = new StreamGame { ServiceType = ServiceEnum.Twitch, SourceId = "1", Name = "Chess" };

        await work.GameRepository.AddAsync(game);

        Assert.NotEqual(0, game.Id);
        await using var verify = _db.CreateWork();
        var stored = await verify.GameRepository.GetAsync(game.Id);
        Assert.Equal("Chess", stored.Name);
    }

    [Fact]
    public async Task AddAsync_with_a_collection_saves_every_entity()
    {
        await using var work = _db.CreateWork();
        var games = Enumerable.Range(1, 3)
            .Select(i => new StreamGame { ServiceType = ServiceEnum.Twitch, SourceId = i.ToString(), Name = $"Game {i}" })
            .ToList();

        await work.GameRepository.AddAsync(games);

        Assert.All(games, g => Assert.NotEqual(0, g.Id));
        Assert.Equal(3, await work.GameRepository.LongCountAsync(g => true));
    }

    [Fact]
    public async Task Queries_exclude_soft_deleted_rows()
    {
        await SeedGameAsync("1");
        await SeedGameAsync("2", deleted: true);
        await using var work = _db.CreateWork();

        var all = await work.GameRepository.GetAllAsync();
        var found = await work.GameRepository.FindAsync(g => g.SourceId == "2");
        var single = await work.GameRepository.SingleOrDefaultAsync(g => g.SourceId == "2");

        Assert.Equal("1", Assert.Single(all).SourceId);
        Assert.Empty(found);
        Assert.Null(single);
        Assert.False(await work.GameRepository.AnyAsync(g => g.SourceId == "2"));
        Assert.True(await work.GameRepository.AnyAsync(g => g.SourceId == "1"));
        Assert.Equal(1, await work.GameRepository.LongCountAsync(g => true));
    }

    [Fact]
    public async Task FindAsync_pages_are_one_based()
    {
        for (var i = 1; i <= 5; i++)
            await SeedGameAsync(i.ToString());
        await using var work = _db.CreateWork();

        var page1 = await work.GameRepository.FindInOrderAsync(g => true, g => -g.Id, page: 1, pageSize: 2);
        var page3 = await work.GameRepository.FindInOrderAsync(g => true, g => -g.Id, page: 3, pageSize: 2);
        var unordered = await work.GameRepository.FindAsync(g => true, page: 2, pageSize: 2);

        Assert.Equal(new[] { "1", "2" }, page1.Select(g => g.SourceId));
        Assert.Equal(new[] { "5" }, page3.Select(g => g.SourceId));
        Assert.Equal(2, unordered.Count());
    }

    [Fact]
    public async Task FindInOrderAsync_orders_descending()
    {
        for (var i = 1; i <= 3; i++)
            await SeedGameAsync(i.ToString());
        await using var work = _db.CreateWork();

        var ordered = await work.GameRepository.FindInOrderAsync(g => true, g => g.Id);

        Assert.Equal(new[] { "3", "2", "1" }, ordered.Select(g => g.SourceId));
    }

    [Fact]
    public async Task FindOrderedAsync_takes_the_largest_keys_first()
    {
        for (var i = 1; i <= 4; i++)
            await SeedGameAsync(i.ToString());
        await using var work = _db.CreateWork();

        var newest = await work.GameRepository.FindOrderedAsync(g => true, g => g.Id, take: 2);

        Assert.Equal(new[] { "4", "3" }, newest.Select(g => g.SourceId));
    }

    [Fact]
    public async Task FirstOrderedAsync_returns_the_largest_match_or_null()
    {
        await SeedGameAsync("1");
        await SeedGameAsync("2");
        await SeedGameAsync("3", deleted: true);
        await using var work = _db.CreateWork();

        var first = await work.GameRepository.FirstOrderedAsync(g => true, g => g.Id);
        var none = await work.GameRepository.FirstOrderedAsync(g => g.SourceId == "missing", g => g.Id);

        Assert.Equal("2", first.SourceId);
        Assert.Null(none);
    }

    [Theory]
    [InlineData(0, 10, 1)]
    [InlineData(10, 10, 1)]
    [InlineData(11, 10, 2)]
    [InlineData(25, 10, 3)]
    public async Task GetPageCountAsync_rounds_up_and_never_returns_zero(int rows, int pageSize, int expected)
    {
        for (var i = 0; i < rows; i++)
            await SeedGameAsync(i.ToString());
        await using var work = _db.CreateWork();

        Assert.Equal(expected, await work.GameRepository.GetPageCountAsync(g => true, pageSize));
    }

    [Fact]
    public async Task LongCountByAsync_groups_non_deleted_rows()
    {
        await SeedGameAsync("1", serviceType: ServiceEnum.Twitch);
        await SeedGameAsync("2", serviceType: ServiceEnum.Twitch);
        await SeedGameAsync("3", serviceType: ServiceEnum.Trovo);
        await SeedGameAsync("4", serviceType: ServiceEnum.YouTube, deleted: true);
        await using var work = _db.CreateWork();

        var counts = await work.GameRepository.LongCountByAsync(g => g.ServiceType);

        Assert.Equal(2, counts[ServiceEnum.Twitch]);
        Assert.Equal(1, counts[ServiceEnum.Trovo]);
        Assert.False(counts.ContainsKey(ServiceEnum.YouTube));
    }

    [Fact]
    public async Task LongDistinctCountAsync_counts_distinct_non_deleted_values()
    {
        await SeedGameAsync("1", serviceType: ServiceEnum.Twitch);
        await SeedGameAsync("2", serviceType: ServiceEnum.Twitch);
        await SeedGameAsync("3", serviceType: ServiceEnum.Trovo);
        await SeedGameAsync("4", serviceType: ServiceEnum.YouTube, deleted: true);
        await using var work = _db.CreateWork();

        Assert.Equal(2, await work.GameRepository.LongDistinctCountAsync(g => g.ServiceType));
    }

    [Fact]
    public async Task UpdateAsync_writes_every_column_of_a_detached_entity()
    {
        var seeded = await SeedGameAsync("1");
        var detached = new StreamGame
        {
            Id = seeded.Id,
            ServiceType = ServiceEnum.Trovo,
            SourceId = "1",
            Name = "Renamed",
            ThumbnailURL = "https://example.invalid/box.png",
            TimeStamp = seeded.TimeStamp,
        };

        await using (var work = _db.CreateWork())
            await work.GameRepository.UpdateAsync(detached);

        await using var verify = _db.CreateWork();
        var stored = await verify.GameRepository.GetAsync(seeded.Id);
        Assert.Equal("Renamed", stored.Name);
        Assert.Equal(ServiceEnum.Trovo, stored.ServiceType);
        Assert.Equal("https://example.invalid/box.png", stored.ThumbnailURL);
    }

    [Fact]
    public async Task UpdateAsync_saves_changes_to_a_tracked_entity()
    {
        var seeded = await SeedGameAsync("1");

        await using (var work = _db.CreateWork())
        {
            var tracked = await work.GameRepository.GetAsync(seeded.Id);
            tracked.Name = "Tracked rename";
            await work.GameRepository.UpdateAsync(tracked);
        }

        await using var verify = _db.CreateWork();
        Assert.Equal("Tracked rename", (await verify.GameRepository.GetAsync(seeded.Id)).Name);
    }

    [Fact]
    public async Task AddOrUpdateAsync_inserts_when_no_row_matches()
    {
        await using var work = _db.CreateWork();
        var game = new StreamGame { ServiceType = ServiceEnum.Twitch, SourceId = "9", Name = "New" };

        await work.GameRepository.AddOrUpdateAsync(game, g => g.ServiceType == ServiceEnum.Twitch && g.SourceId == "9");

        Assert.NotEqual(0, game.Id);
        Assert.Equal(1, await work.GameRepository.LongCountAsync(g => true));
    }

    [Fact]
    public async Task AddOrUpdateAsync_updates_the_matching_row_in_place()
    {
        var seeded = await SeedGameAsync("9");
        await using var work = _db.CreateWork();
        var incoming = new StreamGame { ServiceType = ServiceEnum.Twitch, SourceId = "9", Name = "Updated" };

        await work.GameRepository.AddOrUpdateAsync(incoming, g => g.ServiceType == ServiceEnum.Twitch && g.SourceId == "9");

        Assert.Equal(seeded.Id, incoming.Id);
        await using var verify = _db.CreateWork();
        var stored = Assert.Single(await verify.GameRepository.GetAllAsync());
        Assert.Equal("Updated", stored.Name);
    }

    [Fact]
    public async Task RemoveAsync_hard_deletes_the_row()
    {
        var keep = await SeedGameAsync("1");
        var remove = await SeedGameAsync("2");

        await using (var work = _db.CreateWork())
            await work.GameRepository.RemoveAsync(remove.Id);

        await using var verify = _db.CreateWork();
        Assert.Null(await verify.GameRepository.GetAsync(remove.Id));
        Assert.NotNull(await verify.GameRepository.GetAsync(keep.Id));
    }

    [Fact]
    public async Task Found_entities_have_their_reference_navigations_loaded()
    {
        var subscription = await _db.SeedSubscriptionAsync(sourceId: "77");
        await using var work = _db.CreateWork();
        var context = work.GetContext();

        var found = await work.SubscriptionRepository.SingleOrDefaultAsync(s => s.Id == subscription.Id);

        Assert.True(context.Entry(found).Reference(s => s.User).IsLoaded);
        Assert.True(context.Entry(found).Reference(s => s.DiscordGuild).IsLoaded);
        Assert.True(context.Entry(found).Reference(s => s.DiscordChannel).IsLoaded);
        Assert.Equal("77", found.User.SourceID);
    }
}
