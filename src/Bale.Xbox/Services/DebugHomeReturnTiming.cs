#if DEBUG_SERVER
using System.Diagnostics;

namespace Bale.Xbox.Services;

/// <summary>
/// Where a Back to the shell spends its time before the fade (docs/ui-memory.md, "Virtualized Home return"), printed to
/// navlog and the log beside <c>ShellPage return prepared</c>. Its phases follow one another and add up to the total:
/// loaded (Back → the shell's Loaded), wait (→ PageFrame's low-priority prepare starts), prepare (UpdateLayout,
/// RestoreFocus, UpdateLayout) and settle (→ the focus retries are done). The other figures overlap them: rowData (row and
/// card models built, rows built of rows shown), decode (bitmap decode kick-offs), layout (explicit UpdateLayout calls;
/// passes counts every layout pass), firstLayout (rows rebuilt → the end of the next layout pass, which creates their
/// containers), containers (card containers when the remembered card took focus), rails (Rail attaches), scroll
/// (RestoreTreeOffsets) and focus (FocusContent → the remembered card focused). UI thread only. Pure C#, so the arithmetic
/// and the line are tested on Linux.
/// </summary>
internal sealed class DebugHomeReturnTiming(Func<long>? clock = null, long frequency = 0)
{
    internal static readonly DebugHomeReturnTiming Shared = new();

    private readonly Func<long> _clock = clock ?? Stopwatch.GetTimestamp;
    private readonly long _frequency = frequency > 0 ? frequency : Stopwatch.Frequency;
    private bool _active;
    private long _begin, _loaded, _prepareStart, _prepareEnd, _rowsBuilt, _focusStart;
    private long _rowData, _decode, _layout, _firstLayout, _rails, _scroll, _focus;
    private int _rowsRealized, _rowsTotal, _cards, _decodes, _layoutCalls, _layoutPasses, _railsAttached, _containers = -1;

    internal bool IsActive => _active;

    /// <summary>A timestamp to pass to the Record methods (cheap; taken whether or not a return is timed).</summary>
    internal long Now() => _clock();

    internal long ElapsedMs(long started) => Ms(Math.Max(0, Now() - started));

    /// <summary>Root-frame Back to the shell: start a new breakdown.</summary>
    internal void Begin()
    {
        _active = true;
        _begin = Now();
        _loaded = _prepareStart = _prepareEnd = _rowsBuilt = _focusStart = 0;
        _rowData = _decode = _layout = _firstLayout = _rails = _scroll = _focus = 0;
        _rowsRealized = _rowsTotal = _cards = _decodes = _layoutCalls = _layoutPasses = _railsAttached = 0;
        _containers = -1;
    }

    /// <summary>Any other root navigation: what is being timed is not a Back to the shell.</summary>
    internal void Cancel() => _active = false;

    internal void MarkLoaded() => Mark(ref _loaded);

    internal void MarkPrepareStart() => Mark(ref _prepareStart);

    internal void MarkPrepareEnd() => Mark(ref _prepareEnd);

    internal void MarkFocusStart() => Mark(ref _focusStart);

    /// <summary>The remembered card took focus; <paramref name="containers"/> card containers existed then. First one counts.</summary>
    internal void MarkFocused(int containers)
    {
        if (!_active || _focusStart == 0 || _containers >= 0) return;
        _focus = Now() - _focusStart;
        _containers = containers;
    }

    /// <summary>Home's rows were rebuilt: <paramref name="realized"/> of <paramref name="total"/> built with <paramref name="cards"/> cards.</summary>
    internal void RecordRowsRebuilt(long started, int realized, int total, int cards)
    {
        if (!_active) return;
        var now = Now();
        _rowData += now - started;
        _rowsRealized += realized;
        _rowsTotal = total;
        _cards += cards;
        _rowsBuilt = now;
        _firstLayout = 0;
    }

    /// <summary>A further row was built while the return was being prepared.</summary>
    internal void RecordRowBuilt(long started, int cards)
    {
        if (!_active) return;
        _rowData += Now() - started;
        _rowsRealized++;
        _cards += cards;
    }

    internal void RecordDecode(long started) => Add(ref _decode, ref _decodes, started);

    internal void RecordLayoutCall(long started) => Add(ref _layout, ref _layoutCalls, started);

    internal void RecordRailAttach(long started) => Add(ref _rails, ref _railsAttached, started);

    internal void RecordScroll(long started)
    {
        if (_active) _scroll += Now() - started;
    }

    /// <summary>A layout pass ended (Rows.LayoutUpdated); the first one after the rows were rebuilt created their containers.</summary>
    internal void RecordLayoutPass()
    {
        if (!_active) return;
        _layoutPasses++;
        if (_rowsBuilt != 0 && _firstLayout == 0) _firstLayout = Math.Max(1, Now() - _rowsBuilt);
    }

    /// <summary>The return is prepared; the line for navlog and the log, or null when no Back to the shell was timed.</summary>
    internal string? Complete(long totalMs)
    {
        if (!_active) return null;
        _active = false;
        var end = Now();
        // A phase whose mark never came reads 0, and the next one starts from the last mark that did.
        var loaded = Phase(_begin, _loaded);
        var wait = Phase(_loaded, _prepareStart);
        var prepare = Phase(_prepareStart, _prepareEnd);
        var settle = Phase(_prepareEnd != 0 ? _prepareEnd : _prepareStart != 0 ? _prepareStart : _loaded != 0 ? _loaded : _begin, end);
        return Format(new Summary(totalMs, loaded, wait, prepare, settle, Ms(_rowData), _rowsRealized, _rowsTotal, _cards,
            Ms(_decode), _decodes, Ms(_layout), _layoutCalls, _layoutPasses, Ms(_firstLayout), _containers, Ms(_rails),
            _railsAttached, Ms(_scroll), Ms(_focus)));
    }

    internal readonly record struct Summary(long TotalMs, long LoadedMs, long WaitMs, long PrepareMs, long SettleMs,
        long RowDataMs, int RowsBuilt, int RowsShown, int Cards, long DecodeMs, int Decodes, long LayoutMs, int LayoutCalls,
        int LayoutPasses, long FirstLayoutMs, int Containers, long RailsMs, int RailsAttached, long ScrollMs, long FocusMs);

    internal static string Format(Summary s) =>
        $"total={s.TotalMs}ms loaded={s.LoadedMs}ms wait={s.WaitMs}ms prepare={s.PrepareMs}ms settle={s.SettleMs}ms | " +
        $"rowData={s.RowDataMs}ms(rows={s.RowsBuilt}/{s.RowsShown},cards={s.Cards}) decode={s.DecodeMs}ms({s.Decodes}) " +
        $"layout={s.LayoutMs}ms(calls={s.LayoutCalls},passes={s.LayoutPasses}) firstLayout={s.FirstLayoutMs}ms " +
        $"containers={(s.Containers >= 0 ? s.Containers.ToString(System.Globalization.CultureInfo.InvariantCulture) : "n/a")} " +
        $"rails={s.RailsMs}ms({s.RailsAttached}) scroll={s.ScrollMs}ms focus={s.FocusMs}ms";

    private void Mark(ref long mark)
    {
        if (_active && mark == 0) mark = Now();
    }

    private void Add(ref long total, ref int count, long started)
    {
        if (!_active) return;
        total += Now() - started;
        count++;
    }

    private long Phase(long from, long to) => from != 0 && to != 0 ? Ms(Math.Max(0, to - from)) : 0;

    private long Ms(long ticks) => (long)Math.Round(ticks * 1000.0 / _frequency);
}
#endif
