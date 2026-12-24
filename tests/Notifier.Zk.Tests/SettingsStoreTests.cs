using System.IO;
using Notifier.Zk.Settings;

namespace Notifier.Zk.Tests;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "settings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Defaults_AreLocalhostAndOneMinute()
    {
        var settings = new AppSettings();

        Assert.Equal("http://localhost:5170", settings.BaseUrl);
        Assert.Equal(60, settings.IntervalSeconds);
    }

    [Theory]
    [InlineData("http://localhost:5170", 5, true)]
    [InlineData("http://localhost:5170", 86400, true)]
    [InlineData("https://example.com", 60, true)]
    [InlineData("http://localhost:5170", 4, false)]
    [InlineData("http://localhost:5170", 86401, false)]
    [InlineData("nije-url", 60, false)]
    public void Validate_ChecksUrlAndInterval(string url, int interval, bool expected)
    {
        var settings = new AppSettings { BaseUrl = url, IntervalSeconds = interval };

        Assert.Equal(expected, SettingsStore.TryValidate(settings, out _));
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        Assert.Equal(new AppSettings(), new SettingsStore(FilePath).Load());
    }

    [Fact]
    public void SaveThenLoad_KeepsValues_AndTrimsSlash()
    {
        var store = new SettingsStore(FilePath);

        store.Save(new AppSettings { BaseUrl = " http://localhost:6000/ ", IntervalSeconds = 10 });

        Assert.Equal(new AppSettings { BaseUrl = "http://localhost:6000", IntervalSeconds = 10 }, store.Load());
    }

    [Theory]
    [InlineData("{ nije json")]
    [InlineData("null")]
    [InlineData("""{"IntervalSeconds":1}""")]
    public void Load_BadFile_ReturnsDefaults(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, content);

        Assert.Equal(new AppSettings(), new SettingsStore(FilePath).Load());
    }
}