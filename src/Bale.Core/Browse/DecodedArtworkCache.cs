using System.Diagnostics.CodeAnalysis;

namespace Bale.Core.Browse;

/// <summary>Byte-bounded ownership of decoded art parked between page visits.</summary>
public sealed class DecodedArtworkCache<TKey, T>(long budget, Action<T> release)
    where TKey : notnull where T : class
{
    public const long CardBudget = 8 * 1024 * 1024;
    private const long Alignment = 64 * 1024;
    private readonly LinkedList<(TKey Key, T Value, long Cost)> _lru = new();
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, T Value, long Cost)>> _entries = new();

    public long Bytes { get; private set; }
    public int Count => _entries.Count;

    /// <summary>RGBA surface estimate, rounded up for each of a software and a GPU backing.</summary>
    public static long CardCost(long surfaceBytes) =>
        surfaceBytes is > 0 and <= CardBudget / 2 ? ((surfaceBytes + Alignment - 1) / Alignment) * Alignment * 2 : 0;

    public bool Park(TKey key, T value, long cost)
    {
        if (cost <= 0 || cost > budget) return false;
        if (TryTake(key, out var previous) && !ReferenceEquals(previous, value)) release(previous);
        while (Bytes > budget - cost && _lru.First is { } oldest)
        {
            var evicted = oldest.Value;
            Remove(oldest);
            release(evicted.Value);
        }
        _entries.Add(key, _lru.AddLast((key, value, cost)));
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

    public void Clear()
    {
        while (_lru.First is { } node)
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
