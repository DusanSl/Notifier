using Notifier.Core.Logic;

namespace Notifier.Core.Models;

public enum PollStatus
{
    Ok,
    ServerUnavailable,
    Error
}

/// <summary>
/// Rezultat jedne provere. BaseUrl je adresa koja je stvarno proverena, da bi aplikacija
/// mogla da odbaci odgovor koji stigne pošto je korisnik već promenio adresu.
/// </summary>
public sealed record PollResult(PollStatus Status, string BaseUrl, DateTimeOffset CheckedAt)
{
    public int Count { get; init; }
    public IReadOnlyList<long> ItemIds { get; init; } = Array.Empty<long>();
    public string TargetUrl { get; init; } = string.Empty;
    public NotificationDecision Notification { get; init; } = NotificationDecision.Silent;
    public string? ErrorMessage { get; init; }
}
