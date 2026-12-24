using Notifier.Core.Logging;
using Notifier.Core.Settings;

namespace Notifier.Core.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "notifier-core-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_folder, "settings.json");
    private SettingsStore<NotifierSettings> Store => new(FilePath);

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void MissingFile_GivesDefaults()
    {
        Assert.Equal(new NotifierSettings(), Store.Load());
        Assert.Empty(new NotifierSettings().Validate());
    }

    [Fact]
    public void SaveAndLoad_KeepsValues_AndNormalizesUrl()
    {
        Store.Save(new NotifierSettings { BaseUrl = "  https://minibiz.example.com/  ", IntervalSeconds = 300 });

        var loaded = Store.Load();

        Assert.Equal("https://minibiz.example.com", loaded.BaseUrl);
        Assert.Equal(300, loaded.IntervalSeconds);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Theory]
    [InlineData("{ nije json")]
    [InlineData("null")]
    [InlineData("""{"BaseUrl":"ftp://server","IntervalSeconds":60}""")]
    [InlineData("""{"BaseUrl":null,"IntervalSeconds":60}""")]
    [InlineData("""{"BaseUrl":"http://server","IntervalSeconds":0}""")]
    public void InvalidFile_GivesDefaults(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, content);

        Assert.Equal(new NotifierSettings(), Store.Load());
    }

    [Theory]
    [InlineData("http://localhost:5170", 60, 0)]
    [InlineData("https://server/minibiz", 5, 0)]
    [InlineData("https://server", 86400, 0)]
    [InlineData("", 60, 1)]
    [InlineData("server", 60, 1)]
    [InlineData("file:///c:/tajna.txt", 60, 1)]
    [InlineData("http://ime:lozinka@server", 60, 1)]
    [InlineData("http://server/?a=1", 60, 1)]
    [InlineData("http://server/#deo", 60, 1)]
    [InlineData("http://server", 4, 1)]
    [InlineData("http://server", 86401, 1)]
    [InlineData("server", 0, 2)]
    public void Validate_ReportsEveryProblem(string url, int interval, int expectedErrors)
    {
        var settings = new NotifierSettings { BaseUrl = url, IntervalSeconds = interval };

        Assert.Equal(expectedErrors, settings.Validate().Count);
    }

    [Fact]
    public void Log_AppendsLines_AndRotatesAtOneMegabyte()
    {
        var path = Path.Combine(_folder, "logs", "app.log");
        var log = new AppLog(path);

        log.Write("prva");
        log.Write("druga");
        Assert.Equal(2, File.ReadAllLines(path).Length);

        File.WriteAllText(path, new string('x', 1024 * 1024));
        log.Write("treća");

        Assert.Single(File.ReadAllLines(path));
        Assert.True(File.Exists(path + ".old"));
    }
}
