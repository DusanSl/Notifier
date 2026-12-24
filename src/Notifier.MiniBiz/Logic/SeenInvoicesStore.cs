using Notifier.Core.Settings;

namespace Notifier.MiniBiz.Logic;

/// <summary>
/// Pamti na disku koje su fakture poslednji put viđene i na kom servisu.
/// </summary>
public sealed class SeenInvoicesStore
{
    private sealed record SeenInvoices(string BaseUrl, IReadOnlyList<long> ItemIds);

    private readonly string _filePath;
    private SeenInvoices? _lastSaved;

    public SeenInvoicesStore(string filePath)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
    }

    /// <summary>
    /// Vraća null ako za ovu adresu servisa nema ispravnog sačuvanog stanja.
    /// </summary>
    public IReadOnlyList<long>? Load(string baseUrl)
    {
        var saved = JsonFile.Read<SeenInvoices>(_filePath);

        return saved?.ItemIds is not null && saved.BaseUrl == baseUrl
            ? saved.ItemIds
            : null;
    }

    /// <summary>
    /// Upisuje samo kad se nešto promenilo, da se disk ne bi dirao pri svakoj proveri.
    /// </summary>
    public void Save(string baseUrl, IReadOnlyList<long> itemIds)
    {
        if (_lastSaved is not null
            && _lastSaved.BaseUrl == baseUrl
            && _lastSaved.ItemIds.SequenceEqual(itemIds))
        {
            return;
        }

        var current = new SeenInvoices(baseUrl, itemIds);
        JsonFile.Write(_filePath, current);
        _lastSaved = current;
    }
}
