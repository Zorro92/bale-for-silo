namespace Bale.Xbox.Services;

/// <summary>
/// A terminal artwork lifetime for an uncached page. The journal owns data, not decoded art.
/// Weak entries include unrealized/replaced rail models without making the owner a bitmap cache.
/// </summary>
internal sealed class UiResourceOwner(Action<Exception>? failure = null)
{
    private readonly List<WeakReference<IUiResource>> _resources = new();
    public bool IsClosed { get; private set; }
    internal bool PreparingFromDisk { get; set; }

    public void Register(IUiResource resource)
    {
        if (IsClosed) Release(resource);
        else
        {
            _resources.Add(new(resource));
            if (_resources.Count % 64 == 0) _resources.RemoveAll(reference => !reference.TryGetTarget(out _));
        }
    }

    public UiResourceCounts Close()
    {
        if (IsClosed) return default;
        IsClosed = true; // close first: a late decode/registration must never refill this owner
        UiResourceCounts released = default;
        foreach (var reference in _resources)
            if (reference.TryGetTarget(out var resource)) released += Release(resource);
        _resources.Clear();
        return released;
    }

    private UiResourceCounts Release(IUiResource resource)
    {
        try { return resource.Release(); }
        catch (Exception ex) { failure?.Invoke(ex); return default; }
    }
}
