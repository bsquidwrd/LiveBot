using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using Discord;
using Discord.Net.Rest;
using Discord.Rest;
using LiveBot.Discord.SlashCommands.Consumers.Streams;

namespace LiveBot.Discord.SlashCommands.Tests;

/// <summary>
/// Sends through Discord.Net's real request queue, because the queue is what refuses or repeats a message.
/// </summary>
public class StreamOnlineConsumerSendTests
{
    private static readonly Embed Embed = new EmbedBuilder().WithDescription("Playing a game").Build();

    private static async Task<IMessageChannel> GetChannelAsync(FakeDiscordApi api)
    {
        var client = new DiscordRestClient(new DiscordRestConfig { RestClientProvider = _ => api });
        await client.LoginAsync(TokenType.Bot, "token", validateToken: false);
        return (IMessageChannel)await client.GetChannelAsync(600);
    }

    [Fact]
    public async Task Notifications_for_one_channel_at_the_same_time_are_each_posted_once()
    {
        var api = new FakeDiscordApi();
        var channel = await GetChannelAsync(api);

        await Task.WhenAll(
            StreamOnlineConsumer.SendDiscordMessage(channel, "first", Embed, TimeSpan.FromSeconds(30)),
            StreamOnlineConsumer.SendDiscordMessage(channel, "second", Embed, TimeSpan.FromSeconds(30)));

        Assert.Equal(["first", "second"], api.Posted.Order());
    }

    [Fact]
    public async Task A_notification_that_times_out_is_not_posted_again()
    {
        var api = new FakeDiscordApi { TimeOutAfterPosting = true };
        var channel = await GetChannelAsync(api);

        await Assert.ThrowsAnyAsync<Exception>(() => StreamOnlineConsumer.SendDiscordMessage(channel, "only", Embed, TimeSpan.FromSeconds(5)));

        Assert.Equal(["only"], api.Posted);
    }

    private sealed class FakeDiscordApi : IRestClient
    {
        private const string User = """{"id":"1","username":"bot","discriminator":"0000","bot":true}""";

        public ConcurrentQueue<string> Posted { get; } = new();

        /// <summary>Discord received the message, but its answer never arrived.</summary>
        public bool TimeOutAfterPosting { get; init; }

        public Task<RestResponse> SendAsync(string method, string endpoint, CancellationToken cancelToken, bool headerOnly, string reason, IEnumerable<KeyValuePair<string, IEnumerable<string>>> requestHeaders) =>
            Task.FromResult(Respond(endpoint switch
            {
                "users/@me" => User,
                "channels/600" => """{"id":"600","type":0,"guild_id":"500","name":"live","position":0,"permission_overwrites":[]}""",
                _ => """{"id":"1","name":"bot","description":""}""",
            }));

        public async Task<RestResponse> SendAsync(string method, string endpoint, string json, CancellationToken cancelToken, bool headerOnly, string reason, IEnumerable<KeyValuePair<string, IEnumerable<string>>> requestHeaders)
        {
            // Long enough for the second message to be sent while the first is still on its way.
            await Task.Delay(100, cancelToken);

            using var body = JsonDocument.Parse(json);
            Posted.Enqueue(body.RootElement.GetProperty("content").GetString()!);
            if (TimeOutAfterPosting)
                throw new TimeoutException();

            return Respond($$"""{"id":"{{Posted.Count}}","channel_id":"600","author":{{User}},"content":"","timestamp":"2026-12-01T18:00:00Z","type":0}""");
        }

        public Task<RestResponse> SendAsync(string method, string endpoint, IReadOnlyDictionary<string, object> multipartParams, CancellationToken cancelToken, bool headerOnly, string reason, IEnumerable<KeyValuePair<string, IEnumerable<string>>> requestHeaders) =>
            throw new NotSupportedException();

        private RestResponse Respond(string json)
        {
            var headers = new Dictionary<string, string>
            {
                ["X-RateLimit-Limit"] = "5",
                ["X-RateLimit-Remaining"] = "4",
                ["X-RateLimit-Reset"] = DateTimeOffset.UtcNow.AddSeconds(5).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            };
            return new RestResponse(HttpStatusCode.OK, headers, new MemoryStream(Encoding.UTF8.GetBytes(json)));
        }

        public void SetHeader(string key, string value) { }

        public void SetCancelToken(CancellationToken cancelToken) { }

        public void Dispose() { }
    }
}
