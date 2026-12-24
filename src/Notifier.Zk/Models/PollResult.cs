using Notifier.Zk.Logic;

namespace Notifier.Zk.Models;

public sealed record PollResult(PollStatus Status, DateTimeOffset CheckedAt)
{
    public int Count { get; init; }
    public string TargetUrl { get; init; } = string.Empty;
    public NotificationDecision? Notification { get; init; }
    public string? ErrorMessage { get; init; }
}