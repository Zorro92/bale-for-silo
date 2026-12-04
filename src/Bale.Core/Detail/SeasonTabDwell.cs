namespace Bale.Core.Detail;

/// <summary>PM-Series-2 / TM-10: a season tab must hold focus for 70 ms before selection.</summary>
public sealed class SeasonTabDwell
{
    public const int Milliseconds = 70;

    private (int Tab, long Started)? _pending;

    public void Begin(int tab, long now) => _pending = (tab, now);

    public void Cancel() => _pending = null;

    public int? Take(int focusedTab, long now)
    {
        if (_pending is not { } pending || pending.Tab != focusedTab || now - pending.Started < Milliseconds)
            return null;
        _pending = null;
        return pending.Tab;
    }

    public long Remaining(long now) =>
        _pending is { } pending ? Math.Max(0, Milliseconds - (now - pending.Started)) : 0;
}
