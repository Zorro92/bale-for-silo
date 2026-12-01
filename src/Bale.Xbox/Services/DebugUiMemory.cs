#if DEBUG_SERVER
namespace Bale.Xbox.Services;

internal enum DebugUiObjectKind { Page, DetailPage, DetailModel, Resource }

/// <summary>Weak managed-wrapper counts, safe to read after GC from the debug worker. No XAML or reflection.</summary>
internal sealed class DebugUiMemoryState
{
    private readonly object _gate = new();
    private readonly List<(WeakReference<object> Target, DebugUiObjectKind Kind, UiResourceCounts Registered)> _objects = new();
    private int _detailCreated;

    internal void Track(object target, DebugUiObjectKind kind, UiResourceCounts registered = default)
    {
        lock (_gate)
        {
            // A cached page can pass through PageFrame many times; count its identity once.
            if (kind is DebugUiObjectKind.Page or DebugUiObjectKind.DetailPage
                && _objects.Any(entry => entry.Target.TryGetTarget(out var old) && ReferenceEquals(old, target))) return;
            _objects.Add((new(target), kind, registered));
            if (kind == DebugUiObjectKind.DetailPage) _detailCreated++;
            if (_objects.Count % 128 == 0) Prune();
        }
    }

    internal string Describe()
    {
        lock (_gate)
        {
            Prune();
            var pages = 0;
            var details = 0;
            var models = 0;
            UiResourceCounts registered = default;
            foreach (var entry in _objects)
            {
                if (!entry.Target.TryGetTarget(out _)) continue;
                switch (entry.Kind)
                {
                    case DebugUiObjectKind.Page: pages++; break;
                    case DebugUiObjectKind.DetailPage: pages++; details++; break;
                    case DebugUiObjectKind.DetailModel: models++; break;
                    case DebugUiObjectKind.Resource: registered += entry.Registered; break;
                }
            }
            return $"live pages={pages} Detail={details} Detail models={models} Detail created={_detailCreated}; registered recipes {registered}";
        }
    }

    private void Prune() => _objects.RemoveAll(entry => !entry.Target.TryGetTarget(out _));
}

internal static class DebugUiMemory
{
    internal static readonly DebugUiMemoryState State = new();
}
#endif
