using Notifier.Core.Logic;

namespace Notifier.MiniBiz.Logic;

/// <summary>
/// Faktura čeka dok je neko ne prihvati ili odbije, pa datum ovde ne igra ulogu: nema
/// resetovanja u ponoć kao u Licence i ZK. Zato se polazi od ID-jeva sačuvanih na disku, da
/// bi se javila i faktura koja je stigla dok aplikacija nije radila.
/// </summary>
public sealed class MiniBizPolicy : INotificationPolicy
{
    private readonly ChangeDetector _detector;

    /// <param name="savedIds">Poslednje viđene fakture, ili null ako sačuvanog stanja nema.</param>
    public MiniBizPolicy(IEnumerable<long>? savedIds)
    {
        _detector = new ChangeDetector(savedIds);
    }

    public NotificationDecision Evaluate(int count, IReadOnlyList<long> itemIds)
    {
        var hasNothingToCompare = !_detector.HasBaseline;
        var newIds = _detector.Process(itemIds);

        if (hasNothingToCompare)
        {
            return count > 0
                ? new NotificationDecision(NotificationKind.Summary, count)
                : NotificationDecision.Silent;
        }

        return newIds.Count > 0
            ? new NotificationDecision(NotificationKind.NewItems, newIds.Count)
            : NotificationDecision.Silent;
    }
}
