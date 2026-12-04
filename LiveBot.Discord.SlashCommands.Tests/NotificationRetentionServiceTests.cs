using LiveBot.Core.Repository.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LiveBot.Discord.SlashCommands.Tests;

public class NotificationRetentionServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly IUnitOfWorkFactory _factory = Substitute.For<IUnitOfWorkFactory>();
    private readonly IUnitOfWork _work = Substitute.For<IUnitOfWork>();
    private readonly TaskCompletionSource<DateTime> _cutoff = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public NotificationRetentionServiceTests()
    {
        _factory.Create().Returns(_work);
    }

    [Fact]
    public async Task Deletes_notifications_older_than_30_days_on_startup()
    {
        _work.NotificationRepository.RemoveOlderThanAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _cutoff.TrySetResult(call.Arg<DateTime>());
                return 3;
            });
        var expected = DateTime.UtcNow.AddDays(-30);
        using var service = new NotificationRetentionService(_factory, NullLogger<NotificationRetentionService>.Instance);

        await service.StartAsync(CancellationToken.None);
        var cutoff = await _cutoff.Task.WaitAsync(Timeout);
        await service.StopAsync(CancellationToken.None);

        Assert.InRange(cutoff, expected.AddMinutes(-1), expected.AddMinutes(1));
        await _work.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task A_failed_delete_does_not_stop_the_service()
    {
        _work.NotificationRepository.RemoveOlderThanAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _cutoff.TrySetResult(call.Arg<DateTime>());
                return Task.FromException<int>(new InvalidOperationException("database unavailable"));
            });
        using var service = new NotificationRetentionService(_factory, NullLogger<NotificationRetentionService>.Instance);

        await service.StartAsync(CancellationToken.None);
        await _cutoff.Task.WaitAsync(Timeout);
        await Task.Delay(100);

        Assert.False(service.ExecuteTask!.IsCompleted);
        await service.StopAsync(CancellationToken.None);
        Assert.True(service.ExecuteTask.IsCompletedSuccessfully);
    }
}
