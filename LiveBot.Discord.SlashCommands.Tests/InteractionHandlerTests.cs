using Discord;
using Discord.Interactions;
using Discord.Rest;
using LiveBot.Discord.SlashCommands.Helpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace LiveBot.Discord.SlashCommands.Tests;

/// <summary>
/// Runs commands through the real InteractionService, because Discord.Net decides how a failure is wrapped and reported.
/// </summary>
public class InteractionHandlerTests
{
    public class TestModule : InteractionModuleBase<IInteractionContext>
    {
        [SlashCommand("user-mistake", "Rejects what the user entered")]
        public Task UserMistake() => throw new ArgumentException("Channel must be a text channel");

        [SlashCommand("bug", "Fails for a reason the user can't fix")]
        public Task Bug() => throw new InvalidOperationException("internal detail");

        [SlashCommand("url", "Takes a URL")]
        public Task Url(Uri url) => Task.CompletedTask;
    }

    /// <returns>The error shown to the user, or null when there was none</returns>
    private static async Task<string?> RunAsync(string command, params (string Name, string Value)[] options)
    {
        using var services = new ServiceCollection().BuildServiceProvider();
        // Compiled lambdas match the app and change how exceptions are nested. RunMode.Sync lets the test await the command.
        var config = new InteractionServiceConfig { UseCompiledLambda = true, DefaultRunMode = RunMode.Sync };
        using var commands = new InteractionService(new DiscordRestClient(), config);
        commands.AddTypeConverter<Uri>(new UriConverter());
        await commands.AddModuleAsync<TestModule>(services);

        var handler = new InteractionHandler(NullLogger<InteractionHandler>.Instance, client: null!, commands, services, new ConfigurationBuilder().Build());
        commands.InteractionExecuted += handler.InteractionExecuted;

        var interaction = Substitute.For<ISlashCommandInteraction>();
        interaction.Data.Name.Returns(command);
        var data = options.Select(option =>
        {
            var entered = Substitute.For<IApplicationCommandInteractionDataOption>();
            entered.Name.Returns(option.Name);
            entered.Type.Returns(ApplicationCommandOptionType.String);
            entered.Value.Returns(option.Value);
            return entered;
        }).ToList();
        interaction.Data.Options.Returns(data);
        var context = Substitute.For<IInteractionContext>();
        context.Interaction.Returns(interaction);

        await commands.ExecuteCommandAsync(context, services);

        return interaction.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IDiscordInteraction.FollowupAsync))
            .SelectMany(call => call.GetArguments().OfType<Embed>())
            .SingleOrDefault()?.Description;
    }

    [Fact]
    public async Task A_command_that_rejects_its_input_tells_the_user_why()
    {
        Assert.Equal("Channel must be a text channel", await RunAsync("user-mistake"));
    }

    [Fact]
    public async Task A_command_that_breaks_does_not_show_the_user_internal_details()
    {
        var error = await RunAsync("bug");

        Assert.NotNull(error);
        Assert.DoesNotContain("internal detail", error);
    }

    [Theory]
    [InlineData("streamer")]
    [InlineData("twitch.tv/streamer")]
    [InlineData("<https://twitch.tv/streamer>")]
    public async Task Input_that_is_not_a_full_url_shows_the_user_an_example(string input)
    {
        var error = await RunAsync("url", ("url", input));

        Assert.NotNull(error);
        Assert.Contains("https://twitch.tv/", error);
    }

    [Fact]
    public async Task A_full_url_is_accepted()
    {
        Assert.Null(await RunAsync("url", ("url", "https://twitch.tv/streamer")));
    }
}
