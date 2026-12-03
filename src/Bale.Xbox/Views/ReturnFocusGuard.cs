namespace Bale.Xbox.Views;

/// <summary>
/// While a page puts focus back on its remembered card, focus that lands elsewhere on the way is not the viewer's
/// choice: Windows' own first-focus pick takes the first card it can reach (on Home's Back, the next row's while the
/// remembered row has no containers yet). Such focus must neither become the remembered card nor cancel the restore.
/// UWP-free, so the sequence is tested on Linux.
/// </summary>
internal sealed class ReturnFocusGuard
{
    private object? _target;
    private int _generation;

    /// <summary>The card a restore is putting focus back on, or null when none is under way.</summary>
    internal object? Target => _target;

    /// <summary>A restore toward <paramref name="target"/> starts; the returned token ends it.</summary>
    internal int Begin(object target)
    {
        _target = target;
        return ++_generation;
    }

    /// <summary>The restore with <paramref name="token"/> ended (focused, given up, or replaced by a newer one).</summary>
    internal void End(int token)
    {
        if (token == _generation) _target = null;
    }

    /// <summary>Whether focus landing on <paramref name="card"/> counts as the viewer's focus.</summary>
    internal bool Accepts(object card) => _target is null || ReferenceEquals(card, _target);
}
