namespace Notifier.Core.Logic;

/// <summary>
/// Poredi itemIds između dve provere i vraća samo nove ID-jeve.
/// Bez sačuvanih ID-jeva prva provera je polazno stanje i ne prijavljuje ništa.
/// </summary>
public sealed class ChangeDetector
{
    private HashSet<long> _previousIds = new();

    public ChangeDetector(IEnumerable<long>? savedIds = null)
    {
        if (savedIds is null)
            return;

        _previousIds = new HashSet<long>(savedIds);
        HasBaseline = true;
    }

    public bool HasBaseline { get; private set; }

    public IReadOnlyList<long> Process(IEnumerable<long> currentIds)
    {
        ArgumentNullException.ThrowIfNull(currentIds);

        var ids = currentIds.Distinct().ToList();
        var newIds = HasBaseline
            ? ids.Where(id => !_previousIds.Contains(id)).ToList()
            : new List<long>();

        _previousIds = new HashSet<long>(ids);
        HasBaseline = true;
        return newIds;
    }

    /// <summary>
    /// Zaboravlja prethodno stanje; sledeća provera postaje novo polazno stanje.
    /// </summary>
    public void Reset()
    {
        _previousIds.Clear();
        HasBaseline = false;
    }
}
