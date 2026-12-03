using System.Diagnostics.CodeAnalysis;

namespace Bale.Core.Browse;

/// <summary>Byte-bounded ownership of decoded art parked between page visits.</summary>
public sealed class DecodedArtworkCache<TKey, T>(long budget, Action<T> release)
    where TKey : notnull where T : class
{
    public long Budget { get; private set; } = budget;
    private const long Alignment = 64 * 1024;
    private readonly LinkedList<(TKey Key, T Value, long Cost)> _lru = new();
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, T Value, long Cost)>> _entries = new();

    public long Bytes { get; private set; }
    public int Count => _entries.Count;

    /// <summary>RGBA surface estimate, rounded up for each of a software and a GPU backing.</summary>
    public static long CardCost(long surfaceBytes) =>
        surfaceBytes is > 0 and <= long.MaxValue / 2 - Alignment ? ((surfaceBytes + Alignment - 1) / Alignment) * Alignment * 2 : 0;

    public bool Contains(TKey key) => _entries.ContainsKey(key);

    public void Resize(long capacity)
    {
        Budget = capacity;
        Trim(capacity);
    }

    public bool Park(TKey key, T value, long cost, bool onlySpare = false)
    {
        if (cost <= 0 || cost > Budget || (onlySpare && (Bytes > Budget - cost || Contains(key)))) return false;
        if (TryTake(key, out var previous) && !ReferenceEquals(previous, value)) release(previous);
        Trim(Budget - cost);
        var item = (key, value, cost);
        _entries.Add(key, onlySpare ? _lru.AddFirst(item) : _lru.AddLast(item));
        Bytes += cost;
        return true;
    }

    public bool TryTake(TKey key, [NotNullWhen(true)] out T? value)
    {
        if (!_entries.TryGetValue(key, out var node))
        {
            value = null;
            return false;
        }

        value = node.Value.Value;
        Remove(node);
        return true;
    }

    public void Clear() => Trim(0);

    private void Trim(long capacity)
    {
        while (Bytes > capacity && _lru.First is { } node)
        {
            var value = node.Value.Value;
            Remove(node);
            release(value);
        }
    }

    private void Remove(LinkedListNode<(TKey Key, T Value, long Cost)> node)
    {
        _entries.Remove(node.Value.Key);
        _lru.Remove(node);
        Bytes -= node.Value.Cost;
    }
}
