using LiveBot.Core.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LiveBot.Repository.Tests;

public class UnitOfWorkTests : IDisposable
{
    private readonly TestDatabase _db = new();

    public void Dispose() => _db.Dispose();

    [Fact]
    public void UnitOfWork_requires_a_context()
    {
        Assert.Throws<ArgumentNullException>(() => new UnitOfWork(null!));
    }

    [Fact]
    public void UnitOfWorkFactory_requires_a_context_factory()
    {
        Assert.Throws<ArgumentNullException>(() => new UnitOfWorkFactory(null!));
    }

    [Fact]
    public async Task UnitOfWorkFactory_creates_a_work_on_a_fresh_context_each_time()
    {
        var factory = new UnitOfWorkFactory(new ContextFactory(_db));

        await using var first = (UnitOfWork)factory.Create();
        await using var second = (UnitOfWork)factory.Create();

        Assert.NotSame(first.GetContext(), second.GetContext());
        Assert.NotNull(first.SubscriptionRepository);
        Assert.Empty(await first.GameRepository.GetAllAsync());
    }

    [Fact]
    public void AddLiveBotDatabase_requires_a_connection_string()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["connectionstring"] = " " })
            .Build();

        Assert.Throws<ArgumentNullException>(() => new ServiceCollection().AddLiveBotDatabase(configuration));
    }

    [Fact]
    public void AddLiveBotDatabase_registers_a_unit_of_work_factory()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["connectionstring"] = "Host=localhost;Database=livebot" })
            .Build();

        using var provider = new ServiceCollection().AddLiveBotDatabase(configuration).BuildServiceProvider();

        Assert.IsType<UnitOfWorkFactory>(provider.GetRequiredService<IUnitOfWorkFactory>());
    }

    private sealed class ContextFactory(TestDatabase db) : IDbContextFactory<LiveBotDBContext>
    {
        public LiveBotDBContext CreateDbContext() => db.CreateContext();
    }
}
