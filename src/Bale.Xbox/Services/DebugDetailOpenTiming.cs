#if DEBUG_SERVER
using System.Diagnostics;
using System.Globalization;

namespace Bale.Xbox.Services;

/// <summary>
/// Where opening a title's Detail spends its time, printed to navlog and the log as <c>DetailOpen timing</c> (the
/// counterpart of <see cref="DebugHomeReturnTiming"/>). Every figure but <c>data</c> is measured from the navigation's
/// start (the A press reaches Frame.Navigate in the same input callback): hero (the hero's data published), firstLayout
/// (the next layout pass after it), art (the logo and backdrop drawn, each also shown; a figure the page did not load reads
/// "-"), castRail (the cast row's first card laid out, "none" without one) and transition (the fade finished). total is
/// the last of those. data is the detail read's own wait (preloaded: answered from the card-focus preload without waiting).
/// The line is printed once all figures that apply are in, or when the page is left first ("incomplete"). UI thread only.
/// After a "|" the line lists the steps in order: "@" points (ms from the start: page constructed, OnNavigatedTo, its
/// load starting, page Loaded, the fade's low-priority prepare, the fade starting) and spans (ms each: ctor,
/// InitializeComponent, layout v2 setup, ShowHero, ShowCast + supporting sections, the fade itself).
/// Pure C#, so the arithmetic and the line are tested on Linux.
/// </summary>
internal sealed class DebugDetailOpenTiming(Func<long>? clock = null, long frequency = 0)
{
    internal static readonly DebugDetailOpenTiming Shared = new();

    private readonly Func<long> _clock = clock ?? Stopwatch.GetTimestamp;
    private readonly long _frequency = frequency > 0 ? frequency : Stopwatch.Frequency;
    private bool _active;
    private long _begin, _dataStart, _data, _hero, _firstLayout, _logo, _backdrop, _cast, _transition;
    private bool? _preloaded;
    private bool _logoDue, _backdropDue, _castKnown, _castNone;
    private readonly List<(string Name, long Ms, bool Span)> _steps = new();

    /// <summary>Receives the finished line (set once by the app; tests read the return values instead).</summary>
    internal Action<string>? Completed { get; set; }

    internal bool IsActive => _active;

    /// <summary>A new Detail is being opened: start a new breakdown (an unfinished one is dropped).</summary>
    internal void Begin()
    {
        _active = true;
        _begin = _clock();
        _dataStart = _data = _hero = _firstLayout = _logo = _backdrop = _cast = _transition = 0;
        _preloaded = null;
        _logoDue = _backdropDue = _castKnown = _castNone = false;
        _steps.Clear();
    }

    /// <summary>A timestamp for <see cref="Span"/> (cheap; taken whether or not an opening is timed).</summary>
    internal long Now() => _clock();

    /// <summary>A step reached (first one of each name counts), in ms from the start.</summary>
    internal void At(string name)
    {
        if (_active && !_steps.Exists(step => step.Name == name && !step.Span)) _steps.Add((name, Since(_clock()), false));
    }

    /// <summary>A step that ran from <paramref name="started"/> until now (first one of each name counts).</summary>
    internal void Span(string name, long started)
    {
        if (_active && !_steps.Exists(step => step.Name == name && step.Span))
            _steps.Add((name, Ms(Math.Max(0, _clock() - started)), true));
    }

    /// <summary>The detail read is requested; <paramref name="preloaded"/> when it was already answered.</summary>
    internal void MarkDataStart(bool preloaded)
    {
        if (!_active || _dataStart != 0) return;
        _dataStart = _clock();
        _preloaded = preloaded;
    }

    internal void MarkDataReady()
    {
        if (_active && _dataStart != 0 && _data == 0) _data = Math.Max(1, _clock() - _dataStart);
    }

    internal string? MarkHero() => Mark(ref _hero);

    /// <summary>A layout pass ended; the first one after the hero was published counts.</summary>
    internal string? RecordLayoutPass() => _active && _hero != 0 ? Mark(ref _firstLayout) : null;

    /// <summary>The page started loading a new logo or backdrop: the line waits for it.</summary>
    internal void ArtRequested(bool logo)
    {
        if (!_active) return;
        if (logo && _logo == 0) _logoDue = true;
        else if (!logo && _backdrop == 0) _backdropDue = true;
    }

    internal string? MarkArt(bool logo) => !_active ? null
        : logo ? (_logoDue ? Mark(ref _logo) : null)
        : (_backdropDue ? Mark(ref _backdrop) : null);

    /// <summary>The cast row's first card is laid out, or (<paramref name="none"/>) this title shows no cast row.</summary>
    internal string? MarkCastRail(bool none)
    {
        if (!_active || _castKnown) return null;
        _castKnown = true;
        _castNone = none;
        return none ? TryComplete() : Mark(ref _cast);
    }

    internal string? MarkTransition() => Mark(ref _transition);

    /// <summary>The page is left before the line was printed: print what is known.</summary>
    internal string? Abandon() => _active ? Finish(complete: false) : null;

    private string? Mark(ref long mark)
    {
        if (!_active) return null;
        if (mark == 0) mark = Math.Max(_begin + 1, _clock());
        return TryComplete();
    }

    private string? TryComplete()
    {
        var done = _hero != 0 && _firstLayout != 0 && _transition != 0 && _castKnown && (_castNone || _cast != 0)
            && (!_logoDue || _logo != 0) && (!_backdropDue || _backdrop != 0);
        return done ? Finish(complete: true) : null;
    }

    private string Finish(bool complete)
    {
        _active = false;
        var end = new[] { _hero, _firstLayout, _logo, _backdrop, _cast, _transition }.Max();
        var art = _logoDue || _backdropDue ? Math.Max(_logoDue ? _logo : 0, _backdropDue ? _backdrop : 0) : 0;
        var artMissing = (_logoDue && _logo == 0) || (_backdropDue && _backdrop == 0);
        var line = Format(new Summary(
            TotalMs: end != 0 ? Since(end) : null,
            DataMs: _data != 0 ? Ms(_data) : null,
            Preloaded: _preloaded,
            HeroMs: At(_hero),
            FirstLayoutMs: At(_firstLayout),
            ArtMs: artMissing ? null : At(art),
            LogoMs: _logoDue ? At(_logo) : null,
            BackdropMs: _backdropDue ? At(_backdrop) : null,
            CastNone: _castNone,
            CastMs: At(_cast),
            TransitionMs: At(_transition),
            Complete: complete)) + FormatSteps(_steps);
        Completed?.Invoke(line);
        return line;
    }

    internal readonly record struct Summary(long? TotalMs, long? DataMs, bool? Preloaded, long? HeroMs, long? FirstLayoutMs,
        long? ArtMs, long? LogoMs, long? BackdropMs, bool CastNone, long? CastMs, long? TransitionMs, bool Complete);

    internal static string Format(Summary s) =>
        $"total={V(s.TotalMs)} data={V(s.DataMs)}(preloaded={(s.Preloaded is { } p ? p ? "yes" : "no" : "-")}) " +
        $"hero={V(s.HeroMs)} firstLayout={V(s.FirstLayoutMs)} art={V(s.ArtMs)}(logo={V(s.LogoMs)},backdrop={V(s.BackdropMs)}) " +
        $"castRail={(s.CastNone ? "none" : V(s.CastMs))} transition={V(s.TransitionMs)}" + (s.Complete ? string.Empty : " incomplete");

    internal static string FormatSteps(IReadOnlyList<(string Name, long Ms, bool Span)> steps) => steps.Count == 0 ? string.Empty
        : " | " + string.Join(" ", steps.Select(step => (step.Span ? step.Name + "=" : step.Name + "@")
            + step.Ms.ToString(CultureInfo.InvariantCulture) + "ms"));

    private static string V(long? ms) => ms is { } value ? value.ToString(CultureInfo.InvariantCulture) + "ms" : "-";

    private long? At(long mark) => mark != 0 ? Since(mark) : null;

    private long Since(long mark) => Ms(Math.Max(0, mark - _begin));

    private long Ms(long ticks) => (long)Math.Round(ticks * 1000.0 / _frequency);
}
#endif
