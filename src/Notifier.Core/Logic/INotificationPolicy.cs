namespace Notifier.Core.Logic;

public enum NotificationKind
{
    None,
    NewItems,
    Summary
}

/// <summary>
/// Count je broj novih stavki za NewItems, a ukupan broj stavki za Summary.
/// </summary>
public sealed record NotificationDecision(NotificationKind Kind, int Count)
{
    public static readonly NotificationDecision Silent = new(NotificationKind.None, 0);
}

/// <summary>
/// Jedina stvar po kojoj se Notifier aplikacije suštinski razlikuju: kada se korisnik
/// obaveštava. Poziva se samo posle uspešne provere.
/// </summary>
public interface INotificationPolicy
{
    NotificationDecision Evaluate(int count, IReadOnlyList<long> itemIds);
}
