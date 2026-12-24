using Notifier.Core.Logic;

namespace Notifier.Core.Tests;

public class DateRolloverWatcherTests
{
    private DateTimeOffset _now = new(2026, 12, 17, 23, 59, 0, TimeSpan.FromHours(1));

    [Fact]
    public void ReportsNewDate_OnlyOnce()
    {
        var watcher = new DateRolloverWatcher(() => _now);

        Assert.False(watcher.HasDateChanged());

        _now = _now.AddMinutes(2);

        Assert.True(watcher.HasDateChanged());
        Assert.False(watcher.HasDateChanged());
    }

    [Fact]
    public void SameDay_IsNotChange()
    {
        var watcher = new DateRolloverWatcher(() => _now);
        watcher.HasDateChanged();

        _now = _now.AddSeconds(30);

        Assert.False(watcher.HasDateChanged());
    }
}
