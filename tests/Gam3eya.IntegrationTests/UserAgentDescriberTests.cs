using FluentAssertions;
using Gam3eya.Application.Common.Helpers;
using Xunit;

namespace Gam3eya.IntegrationTests;

public class UserAgentDescriberTests
{
    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36", "Chrome على Windows")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/120.0 Safari/537.36 Edg/120.0", "Edge على Windows")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Mobile/15E148 Safari/604.1", "Safari على iPhone")]
    [InlineData("Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 Chrome/120.0 Mobile Safari/537.36", "Chrome على Android")]
    [InlineData("Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7; rv:121.0) Gecko/20100101 Firefox/121.0", "Firefox على macOS")]
    [InlineData("", "جهاز غير معروف")]
    [InlineData(null, "جهاز غير معروف")]
    public void Describe_returns_readable_label(string? ua, string expected)
    {
        UserAgentDescriber.Describe(ua).Should().Be(expected);
    }

    [Fact]
    public void Truncate_caps_length()
    {
        UserAgentDescriber.Truncate(new string('a', 2000))!.Length
            .Should().Be(UserAgentDescriber.MaxStoredLength);
    }
}
