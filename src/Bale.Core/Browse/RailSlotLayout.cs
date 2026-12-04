using Bale.Core.Layout;
using Bale.Core.Native;

namespace Bale.Core.Browse;

/// <summary>
/// Symmetric slot-grid sizing and whole-slot horizontal scrolling for TV card rails.
/// Keeps all <see cref="VisibleSlots"/> resting cards plus their focus lift inside the title-safe lines
/// (owner decision 2026-12-01; Apple TV HIG "Make partially hidden content look symmetrical"),
/// and advances by whole pitches (<see cref="Pitch"/>) so start and end positions sit on the same grid.
/// <para>The math lives in Rust (native/bale-core/src/rail/layout.rs, docs/rust-port.md "Rail model (phase 1)"); this
/// record holds the numbers and forwards.</para>
/// </summary>
public sealed record RailSlotLayout(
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

    /// <summary>
    /// Keep a v1 rail's configured card size, item gap and resting start. Derive the number of
    /// whole cards that fit in the canvas so the model scrolls on the grid (FR-8).
    /// </summary>
    public static RailSlotLayout FromFixedCards(double canvasWidth, double left, double right, double gap,
        double cardWidth, double cardHeight)
    {
        var slots = Math.Max(1, (int)Math.Floor((canvasWidth - left - right + gap) / (cardWidth + gap)));
        return new(canvasWidth, left, slots, gap, 0, cardWidth, cardHeight, 0);
    }

    public double SafeWidth => Metrics().SafeWidth;
    public double FrameWidth => Metrics().FrameWidth;
    public double SideInset => Metrics().SideInset;

    /// <summary>
    /// Right padding on a ListView whose item containers already carry a trailing <see cref="Gap"/> margin
    /// (SkylineCardItemGap), so ScrollableWidth equals (itemCount - VisibleSlots) * Pitch exactly.
    /// </summary>
    public double TrailingInset => Metrics().TrailingInset;

    public double FrameStart => Metrics().FrameStart;
    public double FrameEnd => Metrics().FrameEnd;
    public double Pitch => Metrics().Pitch;
    public int PosterPixelWidth => Metrics().PosterPixelWidth;
    public int PosterPixelHeight => Metrics().PosterPixelHeight;

    /// <summary>Floor to the nearest 0.5 epx so every edge lands on a whole physical pixel at 1080p (2x).</summary>
    public static double FloorToHalf(double value) => BaleCoreRail.bale_core_rail_floor_to_half(value);

    /// <summary>Round to the nearest 0.5 epx so derived heights also land on whole physical pixels at 1080p (2x).</summary>
    public static double RoundToHalf(double value) => BaleCoreRail.bale_core_rail_round_to_half(value);

    public static RailSlotLayout Measure(
        int visibleSlots,
        double gap,
        double minBreathing,
        double heightOverWidth = PosterAspectRatio,
        double canvasWidth = XboxCanvasWidth,
        double safeInset = XboxSafeInset)
    {
        NativeSlotLayout layout;
        unsafe
        {
            var status = BaleCoreRail.bale_core_rail_layout_measure(visibleSlots, gap, minBreathing, heightOverWidth, canvasWidth, safeInset, &layout);
            switch (status)
            {
                case 0: break;
                case 1: throw new ArgumentOutOfRangeException(nameof(visibleSlots));
                case 2: throw new ArgumentOutOfRangeException(nameof(gap));
                case 3: throw new ArgumentOutOfRangeException(nameof(minBreathing));
                case 4: throw new ArgumentOutOfRangeException(nameof(heightOverWidth));
                case 5: throw new ArgumentOutOfRangeException(nameof(canvasWidth));
                case 6: throw new ArgumentOutOfRangeException(nameof(safeInset));
                case 7: throw new ArgumentOutOfRangeException(nameof(visibleSlots), "Slots, gap, and breathing do not fit inside the safe width.");
                default: throw new BaleCoreException("rail layout measure failed");
            }
        }
        return new RailSlotLayout(layout.CanvasWidth, layout.SafeInset, layout.VisibleSlots, layout.Gap, layout.MinBreathing,
            layout.CardWidth, layout.CardHeight, layout.Breathing);
    }

    public unsafe double FocusedStart(double focusScale = DefaultFocusScale, double ringOutset = 0)
    {
        var layout = NativeSlotLayout.From(this);
        return BaleCoreRail.bale_core_rail_layout_focused_start(&layout, focusScale, ringOutset);
    }

    public unsafe double FocusedEnd(double focusScale = DefaultFocusScale, double ringOutset = 0)
    {
        var layout = NativeSlotLayout.From(this);
        return BaleCoreRail.bale_core_rail_layout_focused_end(&layout, focusScale, ringOutset);
    }

    public unsafe bool FitsWithinSafeLines(double focusScale = DefaultFocusScale, double ringOutset = 0)
    {
        var layout = NativeSlotLayout.From(this);
        return BaleCoreRail.bale_core_rail_layout_fits(&layout, focusScale, ringOutset) != 0;
    }

    /// <summary>Snap a measured or saved offset to the nearest pitch within the row's current extent.</summary>
    public unsafe double SnapOffset(int itemCount, double offset)
    {
        var layout = NativeSlotLayout.From(this);
        return BaleCoreRail.bale_core_rail_layout_snap_offset(&layout, itemCount, offset);
    }

    /// <summary>The row's end offset: whole pitches past its visible slots, 0 for a row that fits them.</summary>
    public unsafe double MaxOffset(int itemCount)
    {
        var layout = NativeSlotLayout.From(this);
        return BaleCoreRail.bale_core_rail_layout_max_offset(&layout, itemCount);
    }

    /// <summary>
    /// The scroll extent a full-width rail of <paramref name="itemCount"/> items lays out: the side inset, a pitch per
    /// item (each container carries its trailing <see cref="Gap"/>) and <see cref="TrailingInset"/>. Minus the canvas
    /// width it is <see cref="MaxOffset"/>, where the last card ends on <see cref="FrameEnd"/>. A virtualizing panel only
    /// estimates its extent and can report more or less while it realizes or as focus moves.
    /// </summary>
    public unsafe double ExtentWidth(int itemCount)
    {
        var layout = NativeSlotLayout.From(this);
        return BaleCoreRail.bale_core_rail_layout_extent_width(&layout, itemCount);
    }

    /// <summary>
    /// Where a rebuilt row goes back to (Home's return): the saved whole-slot offset, kept exactly when the remembered
    /// item (<paramref name="itemIndex"/>, -1 for none) is visible there, else the nearest offset that shows it (a card
    /// that moved, e.g. to the front of Continue Watching after playback). An Explore all tile is one of the
    /// <paramref name="itemCount"/> items. Null while the row cannot hold the saved offset yet, with fewer items than it
    /// needs or a measured extent (<paramref name="scrollableWidth"/>) short of the target: clamping then would lose an
    /// end position for good. <paramref name="force"/> takes the row as it is now (a refresh shortened it).
    /// </summary>
    public unsafe double? RestoreOffset(double savedOffset, int itemIndex, int itemCount, double scrollableWidth, bool force = false)
    {
        var layout = NativeSlotLayout.From(this);
        double target;
        return BaleCoreRail.bale_core_rail_layout_restore_offset(&layout, savedOffset, itemIndex, itemCount, scrollableWidth,
            force ? (byte)1 : (byte)0, &target) != 0 ? target : null;
    }

    /// <summary>
    /// Whole-slot target scroll offset for focusing <paramref name="itemIndex"/> in a row of <paramref name="itemCount"/> items.
    /// Walking across the currently visible slots does not scroll; leaving slot 1 or slot N advances by one <see cref="Pitch"/>.
    /// Rows of at most <see cref="VisibleSlots"/> items stay at 0, and returning to index 0 always restores offset 0.
    /// </summary>
    public unsafe double ScrollOffset(int itemIndex, int itemCount, double currentOffset)
    {
        var layout = NativeSlotLayout.From(this);
        return BaleCoreRail.bale_core_rail_layout_scroll_offset(&layout, itemIndex, itemCount, currentOffset);
    }

    private unsafe NativeSlotMetrics Metrics()
    {
        var layout = NativeSlotLayout.From(this);
        NativeSlotMetrics metrics;
        return BaleCoreRail.bale_core_rail_layout_metrics(&layout, &metrics) != 0
            ? metrics
            : throw new BaleCoreException("rail layout metrics failed");
    }
}
