using LiveBot.Core.Repository.Interfaces;
using LiveBot.Core.Repository.Interfaces.Monitor;
using LiveBot.Discord.SlashCommands.Modules;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LiveBot.Discord.SlashCommands.Tests;

public class MonitorModuleTests
{
    [Fact]
    public async Task A_profile_url_without_a_streamer_is_rejected_with_a_message_for_the_user()
    {
        var monitor = Substitute.For<ILiveBotMonitor>();
        monitor.IsEnabled.Returns(true);
        monitor.IsValid("https://twitch.tv/missing").Returns(true);
        monitor.GetUser().ReturnsForAnyArgs(Task.FromResult<ILiveBotUser>(null!));
        var module = new MonitorModule(NullLogger<MonitorModule>.Instance, Substitute.For<IUnitOfWork>(), [monitor]);

        var error = await Assert.ThrowsAsync<ArgumentException>(() => module.DeleteStreamMonitor(new Uri("https://twitch.tv/missing")));

        Assert.Equal("Could not find a streamer at <https://twitch.tv/missing>", error.Message);
    }
}
