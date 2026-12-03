// The C# original, before the Rust port (docs/rust-port.md, "Rail model (phase 1)"), for differential tests only.
using Bale.Core.Layout;

using Bale.Core.Browse;

namespace Bale.Core.Tests.Reference;

/// <summary>
/// Symmetric slot-grid sizing and whole-slot horizontal scrolling for TV card rails.
/// Keeps all <see cref="VisibleSlots"/> resting cards plus their focus lift inside the title-safe lines
/// (owner decision 2026-12-01; Apple TV HIG "Make partially hidden content look symmetrical"),
/// and advances by whole pitches (<see cref="Pitch"/>) so start and end positions sit on the same grid.
/// </summary>
internal sealed record RailSlotLayout(
    double CanvasWidth,
    double SafeInset,
    int VisibleSlots,
    double Gap,
    double MinBreathing,
    double CardWidth,
    double CardHeight,
    double Breathing)
{
    public const double XboxCanvasWidth = 960;
    public const double XboxSafeInset = 48;
    public const double XboxSafeWidth = XboxCanvasWidth - 2 * XboxSafeInset;
    public const double PosterAspectRatio = 1.5;
    public const double DefaultFocusScale = 1.05;
    public const int PixelScaleAt1080p = 2;

    /// <summary>Layout rounding: scroll offsets and extents this close (epx) are the same position.</summary>
    public const double OffsetTolerance = 1;

    /// <summary>
    /// Calendar day shelf on Xbox (960x540, 48 epx safe sides, 6 slots, 20 epx gap, 10 epx breathing):
    /// 124x186 cards spanning 58..902 epx at rest. Derived by the same rule that yields tvOS's 260 pt
    /// (130 epx) cards at Apple's 80 pt inset (CalendarEventCard.swift:38-42, CalendarDayShelf.swift:80,135);
    /// Android TV uses 124x186 dp with an 18 dp gap (TvCalendarScreen.kt:1409-1411).
    /// </summary>
    public static RailSlotLayout Calendar { get; } = Measure(
        visibleSlots: 6,
        gap: 20,
        minBreathing: 10,
        heightOverWidth: PosterAspectRatio);

    /// <summary>Home and library landing poster shelves (MediaCard.swift, dense 176 pt poster width).</summary>
    public static RailSlotLayout HomePoster { get; } = Measure(visibleSlots: 8, gap: 20, minBreathing: 10);

    /// <summary>Home and library landing thumbnail shelves (SiloTheme.swift:154-156, 360x200 pt aspect).</summary>
    public static RailSlotLayout HomeLandscape { get; } = Measure(
        visibleSlots: 4, gap: 20, minBreathing: 10, heightOverWidth: 200d / 360d);

    /// <summary>Every Xbox rail preset sized by this rule.</summary>
    public static IReadOnlyList<RailSlotLayout> XboxPresets { get; } = [Calendar, HomePoster, HomeLandscape];

    /// <summary>Use the token grid directly, including the platform's rounding.</summary>
    public static RailSlotLayout FromTokens(LayoutTokens tokens, CardSlots slots) =>
        new(tokens.Platform.Width, tokens.SafeLeft, slots.Count, tokens.GapMedium, tokens.FocusReach,
            slots.Width, slots.Height, slots.LeftPositions[0] - tokens.SafeLeft);

    public double SafeWidth => CanvasWidth - 2 * SafeInset;
    public double FrameWidth => VisibleSlots * CardWidth + (VisibleSlots - 1) * Gap;
    public double SideInset => SafeInset + Breathing;

    /// <summary>
    /// Right padding on a ListView whose item containers already carry a trailing <see cref="Gap"/> margin
    /// (SkylineCardItemGap), so ScrollableWidth equals (itemCount - VisibleSlots) * Pitch exactly.
    /// </summary>
    public double TrailingInset => Math.Max(0, CanvasWidth - FrameEnd - Gap);

    public double FrameStart => SideInset;
    public double FrameEnd => SideInset + FrameWidth;
    public double Pitch => CardWidth + Gap;
    public int PosterPixelWidth => (int)Math.Ceiling(CardWidth * PixelScaleAt1080p);
    public int PosterPixelHeight => (int)Math.Ceiling(CardHeight * PixelScaleAt1080p);

    /// <summary>Floor to the nearest 0.5 epx so every edge lands on a whole physical pixel at 1080p (2x).</summary>
    public static double FloorToHalf(double value) => Math.Floor(value * 2d) / 2d;

    /// <summary>Round to the nearest 0.5 epx so derived heights also land on whole physical pixels at 1080p (2x).</summary>
    public static double RoundToHalf(double value) => Math.Round(value * 2d, MidpointRounding.AwayFromZero) / 2d;

    public static RailSlotLayout Measure(
        int visibleSlots,
        double gap,
        double minBreathing,
        double heightOverWidth = PosterAspectRatio,
        double canvasWidth = XboxCanvasWidth,
        double safeInset = XboxSafeInset)
    {
        if (visibleSlots <= 0) throw new ArgumentOutOfRangeException(nameof(visibleSlots));
        if (gap < 0) throw new ArgumentOutOfRangeException(nameof(gap));
        if (minBreathing < 0) throw new ArgumentOutOfRangeException(nameof(minBreathing));
        if (heightOverWidth <= 0) throw new ArgumentOutOfRangeException(nameof(heightOverWidth));
        if (canvasWidth <= 0) throw new ArgumentOutOfRangeException(nameof(canvasWidth));
        if (safeInset < 0 || 2 * safeInset >= canvasWidth) throw new ArgumentOutOfRangeException(nameof(safeInset));

        var safeWidth = canvasWidth - 2 * safeInset;
        var rawWidth = (safeWidth - 2 * minBreathing - (visibleSlots - 1) * gap) / visibleSlots;
        var cardWidth = FloorToHalf(rawWidth);
        if (cardWidth <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(visibleSlots), "Slots, gap, and breathing do not fit inside the safe width.");
        }

        var cardHeight = RoundToHalf(cardWidth * heightOverWidth);
        var frameWidth = visibleSlots * cardWidth + (visibleSlots - 1) * gap;
        var breathing = (safeWidth - frameWidth) / 2d;
        return new RailSlotLayout(canvasWidth, safeInset, visibleSlots, gap, minBreathing, cardWidth, cardHeight, breathing);
    }

    public double FocusedStart(double focusScale = DefaultFocusScale, double ringOutset = 0) =>
        FrameStart - CardWidth * (focusScale - 1d) / 2d - ringOutset * focusScale;

    public double FocusedEnd(double focusScale = DefaultFocusScale, double ringOutset = 0) =>
        FrameEnd + CardWidth * (focusScale - 1d) / 2d + ringOutset * focusScale;

    public bool FitsWithinSafeLines(double focusScale = DefaultFocusScale, double ringOutset = 0) =>
        FocusedStart(focusScale, ringOutset) >= SafeInset
        && FocusedEnd(focusScale, ringOutset) <= CanvasWidth - SafeInset;

    /// <summary>Snap a measured or saved offset to the nearest pitch within the row's current extent.</summary>
    public double SnapOffset(int itemCount, double offset) =>
        FirstSlot(itemCount, offset) * Pitch;

    /// <summary>The row's end offset: whole pitches past its visible slots, 0 for a row that fits them.</summary>
    public double MaxOffset(int itemCount) => Math.Max(0, itemCount - VisibleSlots) * Pitch;

    /// <summary>
    /// The scroll extent a full-width rail of <paramref name="itemCount"/> items lays out: the side inset, a pitch per
    /// item (each container carries its trailing <see cref="Gap"/>) and <see cref="TrailingInset"/>. Minus the canvas
    /// width it is <see cref="MaxOffset"/>, where the last card ends on <see cref="FrameEnd"/>. A virtualizing panel only
    /// estimates its extent and can report more or less while it realizes or as focus moves.
    /// </summary>
    public double ExtentWidth(int itemCount) => SideInset + itemCount * Pitch + TrailingInset;

    /// <summary>
    /// Where a rebuilt row goes back to (Home's return): the saved whole-slot offset, kept exactly when the remembered
    /// item (<paramref name="itemIndex"/>, -1 for none) is visible there, else the nearest offset that shows it (a card
    /// that moved, e.g. to the front of Continue Watching after playback). An Explore all tile is one of the
    /// <paramref name="itemCount"/> items. Null while the row cannot hold the saved offset yet, with fewer items than it
    /// needs or a measured extent (<paramref name="scrollableWidth"/>) short of the target: clamping then would lose an
    /// end position for good. <paramref name="force"/> takes the row as it is now (a refresh shortened it).
    /// </summary>
    public double? RestoreOffset(double savedOffset, int itemIndex, int itemCount, double scrollableWidth, bool force = false)
    {
        var saved = Math.Max(0, Math.Round(savedOffset / Pitch, MidpointRounding.AwayFromZero)) * Pitch;
        if (!force && saved > MaxOffset(itemCount)) return null;
        var target = itemIndex >= 0 && itemIndex < itemCount
            ? ScrollOffset(itemIndex, itemCount, saved)
            : SnapOffset(itemCount, saved);
        return force || target <= scrollableWidth + OffsetTolerance ? target : null;
    }

    private int FirstSlot(int itemCount, double offset) =>
        Math.Clamp((int)Math.Round(offset / Pitch, MidpointRounding.AwayFromZero), 0, Math.Max(0, itemCount - VisibleSlots));

    /// <summary>
    /// Whole-slot target scroll offset for focusing <paramref name="itemIndex"/> in a row of <paramref name="itemCount"/> items.
    /// Walking across the currently visible slots does not scroll; leaving slot 1 or slot N advances by one <see cref="Pitch"/>.
    /// Rows of at most <see cref="VisibleSlots"/> items stay at 0, and returning to index 0 always restores offset 0.
    /// </summary>
    public double ScrollOffset(int itemIndex, int itemCount, double currentOffset)
    {
        if (itemCount <= VisibleSlots || itemIndex <= 0)
        {
            return 0;
        }

        var clampedIndex = Math.Clamp(itemIndex, 0, itemCount - 1);
        var maxFirstSlot = itemCount - VisibleSlots;
        var firstSlot = FirstSlot(itemCount, currentOffset);

        int targetFirstSlot;
        if (clampedIndex < firstSlot)
        {
            targetFirstSlot = clampedIndex;
        }
        else if (clampedIndex >= firstSlot + VisibleSlots)
        {
            targetFirstSlot = clampedIndex - VisibleSlots + 1;
        }
        else
        {
            targetFirstSlot = firstSlot;
        }

        return Math.Clamp(targetFirstSlot, 0, maxFirstSlot) * Pitch;
    }
}
