using LiveBot.Core.Repository.Static;

namespace LiveBot.Core.Tests;

public class ServiceUtilsTests
{
    [Theory]
    [InlineData(ServiceEnum.Twitch, 0x9146FFu)]
    [InlineData(ServiceEnum.YouTube, 0xF80000u)]
    [InlineData(ServiceEnum.Trovo, 0x37BB76u)]
    [InlineData(ServiceEnum.None, 0xFFFFFFu)]
    public void GetAlertColor_returns_the_brand_color_for_each_service(ServiceEnum service, uint expected)
    {
        Assert.Equal(expected, service.GetAlertColor());
    }

    [Theory]
    [InlineData("https://twitch.tv/somestreamer", ServiceEnum.Twitch)]
    [InlineData("https://www.twitch.tv/some_streamer", ServiceEnum.Twitch)]
    [InlineData("http://m.twitch.tv/streamer123", ServiceEnum.Twitch)]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", ServiceEnum.YouTube)]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", ServiceEnum.YouTube)]
    [InlineData("https://trovo.live/somestreamer", ServiceEnum.Trovo)]
    [InlineData("https://example.com/somestreamer", ServiceEnum.None)]
    [InlineData("https://nottwitch.tv.example.com/streamer", ServiceEnum.None)]
    public void ToServiceEnum_identifies_the_service_from_a_url(string url, ServiceEnum expected)
    {
        Assert.Equal(expected, new Uri(url).ToServiceEnum());
    }
}
