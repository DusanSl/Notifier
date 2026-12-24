using Notifier.Core.Logic;

namespace Notifier.Core.Tests;

public class UrlPolicyTests
{
    [Theory]
    [InlineData("http://localhost:5170/minibiz", true)]
    [InlineData("https://example.com/fakture?id=1", true)]
    [InlineData("  https://example.com  ", true)]
    [InlineData("file:///c:/windows/system32/calc.exe", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("ms-settings:notifications", false)]
    [InlineData("/minibiz", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void OnlyHttpAndHttps_MayBeOpened(string? url, bool expected)
    {
        Assert.Equal(expected, UrlPolicy.TryCreateSafeBrowserUri(url, out var uri));
        Assert.Equal(expected, uri is not null);
    }
}
