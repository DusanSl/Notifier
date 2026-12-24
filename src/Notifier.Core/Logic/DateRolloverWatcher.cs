namespace Notifier.Core.Logic;

/// <summary>
/// Detektuje prelazak na novi lokalni datum. Potreban je aplikacijama koje prate
/// šta ističe danas (Licence, ZK). MiniBiz ga ne koristi.
/// </summary>
public sealed class DateRolloverWatcher
{
    private readonly Func<DateTimeOffset> _now;
    private DateTime? _lastDate;

    public DateRolloverWatcher(Func<DateTimeOffset> now)
    {
        _now = now ?? throw new ArgumentNullException(nameof(now));
    }

    /// <summary>
    /// Vraća true ako se datum promenio od prethodnog poziva. Prvi poziv samo pamti datum.
    /// </summary>
    public bool HasDateChanged()
    {
        var today = _now().Date;
        var changed = _lastDate is not null && _lastDate != today;
        _lastDate = today;
        return changed;
    }
}
