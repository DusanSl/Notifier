namespace Notifier.MockApi;

public sealed record MiniBizSnapshot(bool Available, IReadOnlyList<long> ItemIds);

/// <summary>
/// Fakture koje čekaju prihvatanje ili odbijanje, u memoriji i thread-safe.
/// Za razliku od licenci i ZK zadataka, faktura ne zavisi od datuma: ostaje u
/// skupu dok je neko ne obradi.
/// </summary>
public sealed class MiniBizState
{
    private readonly object _sync = new();
    private readonly List<long> _itemIds = new();
    private long _lastId;
    private bool _available;

    public MiniBizState() => Reset();

    public void Reset()
    {
        lock (_sync)
        {
            _itemIds.Clear();
            _itemIds.AddRange(new long[] { 201, 202, 203 });
            _lastId = 203;
            _available = true;
        }
    }

    public MiniBizSnapshot Get()
    {
        lock (_sync)
            return new MiniBizSnapshot(_available, _itemIds.ToArray());
    }

    /// <summary>
    /// Dodaje novu fakturu. ID se nikad ne ponavlja, ni kad je poslednja faktura obrađena.
    /// </summary>
    public long Add()
    {
        lock (_sync)
        {
            _itemIds.Add(++_lastId);
            return _lastId;
        }
    }

    /// <summary>
    /// Faktura je prihvaćena ili odbijena, pa više ne čeka.
    /// </summary>
    public bool Resolve(long id)
    {
        lock (_sync)
            return _itemIds.Remove(id);
    }

    /// <summary>
    /// Jedna faktura se obradi, a druga stigne u istom koraku: ukupan broj ostaje isti.
    /// </summary>
    public ReplaceResult Replace(long remove, long add)
    {
        if (remove == add)
            return ReplaceResult.InvalidArguments;

        lock (_sync)
        {
            if (!_itemIds.Contains(remove))
                return ReplaceResult.ItemNotFound;

            if (_itemIds.Contains(add))
                return ReplaceResult.ItemAlreadyExists;

            _itemIds.Remove(remove);
            _itemIds.Add(add);
            _lastId = Math.Max(_lastId, add);
            return ReplaceResult.Ok;
        }
    }

    public void SetAvailability(bool available)
    {
        lock (_sync)
            _available = available;
    }
}
