namespace Notifier.Zk.Settings;

public sealed record AppSettings
{
    public string BaseUrl { get; init; } = "http://localhost:5170";
    public int IntervalSeconds { get; init; } = 60;
}