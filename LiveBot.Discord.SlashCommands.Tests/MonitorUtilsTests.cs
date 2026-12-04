using System.Linq.Expressions;
using Discord;
using LiveBot.Core.Repository.Interfaces;
using LiveBot.Core.Repository.Models.Streams;
using LiveBot.Discord.SlashCommands.Helpers;
using NSubstitute;

namespace LiveBot.Discord.SlashCommands.Tests;

public class MonitorUtilsTests
{
    private readonly StreamSubscription _subscription = new() { Id = 42 };
    private readonly List<RoleToMention> _stored = [];
    private readonly IUnitOfWork _work = Substitute.For<IUnitOfWork>();

    public MonitorUtilsTests()
    {
        var repository = _work.RoleToMentionRepository;
        repository.FindAsync(Arg.Any<Expression<Func<RoleToMention, bool>>>())
            .Returns(call => _stored.Where(call.Arg<Expression<Func<RoleToMention, bool>>>().Compile()).ToList().AsEnumerable());
        repository.SingleOrDefaultAsync(Arg.Any<Expression<Func<RoleToMention, bool>>>())
            .Returns(call => _stored.FirstOrDefault(call.Arg<Expression<Func<RoleToMention, bool>>>().Compile())!);
    }

    private RoleToMention Store(ulong roleId, long id)
    {
        var role = new RoleToMention { Id = id, StreamSubscription = _subscription, DiscordRoleId = roleId };
        _stored.Add(role);
        return role;
    }

    [Fact]
    public async Task ConsolidateRoleMentions_does_nothing_without_roles()
    {
        var updated = await MonitorUtils.ConsolidateRoleMentions(_work, _subscription, null, null);

        Assert.False(updated);
        Assert.Empty(_work.RoleToMentionRepository.ReceivedCalls());
    }

    [Fact]
    public async Task ConsolidateRoleMentions_adds_new_roles()
    {
        var updated = await MonitorUtils.ConsolidateRoleMentions(_work, _subscription, Roles.Create("Fans", 10), null, Roles.Create("Mods", 20));

        Assert.True(updated);
        await _work.RoleToMentionRepository.Received(1).AddAsync(Arg.Is<RoleToMention>(r => r.DiscordRoleId == 10 && r.StreamSubscription == _subscription));
        await _work.RoleToMentionRepository.Received(1).AddAsync(Arg.Is<RoleToMention>(r => r.DiscordRoleId == 20 && r.StreamSubscription == _subscription));
    }

    [Fact]
    public async Task ConsolidateRoleMentions_removes_roles_no_longer_selected_and_keeps_the_rest()
    {
        Store(roleId: 10, id: 1);
        Store(roleId: 20, id: 2);
        Store(roleId: 30, id: 3);

        var updated = await MonitorUtils.ConsolidateRoleMentions(_work, _subscription, Roles.Create("Mods", 20), Roles.Create("New", 40));

        Assert.True(updated);
        await _work.RoleToMentionRepository.Received(1).RemoveRangeAsync(Arg.Is<IReadOnlyCollection<long>>(ids => ids.Order().SequenceEqual(new long[] { 1, 3 })));
        await _work.RoleToMentionRepository.Received(1).AddAsync(Arg.Is<RoleToMention>(r => r.DiscordRoleId == 40));
        await _work.RoleToMentionRepository.DidNotReceive().AddAsync(Arg.Is<RoleToMention>(r => r.DiscordRoleId == 20));
    }

    [Fact]
    public void GetSubscriptionComponents_wires_paging_and_delete_buttons()
    {
        var components = MonitorUtils.GetSubscriptionComponents(_subscription, previousSpot: 3, nextSpot: 5);

        var buttons = components.Components.SelectMany(row => ((ActionRowComponent)row).Components).Cast<ButtonComponent>().ToList();
        Assert.Equal(new[] { "monitor.list:3", "monitor.list:5", "monitor.delete:42" }, buttons.Select(b => b.CustomId));
        Assert.Equal(ButtonStyle.Danger, buttons[2].Style);
    }
}

public class UriUtilsTests
{
    [Theory]
    [InlineData("check out https://twitch.tv/streamer now", "https://twitch.tv/streamer")]
    [InlineData("first http://a.example.com/x then https://b.example.com/y", "http://a.example.com/x")]
    [InlineData("https://trovo.live/streamer", "https://trovo.live/streamer")]
    public void FindFirstUri_returns_the_first_url_in_the_text(string input, string expected)
    {
        Assert.Equal(new Uri(expected), UriUtils.FindFirstUri(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no links here")]
    [InlineData("twitch.tv/streamer")]
    public void FindFirstUri_returns_null_without_a_scheme_qualified_url(string input)
    {
        Assert.Null(UriUtils.FindFirstUri(input));
    }
}
