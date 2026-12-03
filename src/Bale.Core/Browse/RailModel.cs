using Bale.Core.Native;

namespace Bale.Core.Browse;

/// <summary>The result of a Left/Right step: focus moved to <see cref="Index"/> with the row at <see cref="Offset"/>, or an edge stop.</summary>
public readonly record struct RailStep(bool Moved, int Index, double Offset)
{
    public static RailStep Edge { get; } = new(false, -1, double.NaN);
}

/// <summary>
/// The indexes a rail view needs at one offset (Rust: rail/model.rs <c>RailWindows</c>). <see cref="OnScreen"/> minus
/// <see cref="Visible"/> are the cards that show only under the edge fade (ui-spec §2.3 rule 4); <see cref="WithEdges"/>
/// adds one slot ahead and <see cref="Prefetch"/> two more (§8 load order).
/// </summary>
public readonly record struct RailWindows(ArtworkWindow Visible, ArtworkWindow OnScreen, ArtworkWindow WithEdges, ArtworkWindow Prefetch);

/// <summary>
/// One rail's model for a view that reads no size back from XAML (ui-spec §6.7 rule 10, docs/rust-port.md "Rail model
/// (phase 1)"): positions on the slot grid, the exact extent, the whole-slot offset, focus moves with edge stops, and
/// the windows to show, fade and load. The model lives in Rust (native/bale-core/src/rail/model.rs). Not thread-affine;
/// calls are serialized by the native handle.
/// </summary>
public sealed class RailModel : IDisposable
{
    private readonly RailModelHandle _handle;

    /// <summary>A rail of <paramref name="cards"/> media cards, plus a trailing Explore all tile, focused on its first item.</summary>
    public unsafe RailModel(RailSlotLayout layout, int cards, bool exploreAll)
    {
        BaleCoreNative.EnsureLoaded();
        Layout = layout;
        var native = NativeSlotLayout.From(layout);
        _handle = BaleCoreRail.bale_core_rail_model_create(&native, cards, exploreAll ? (byte)1 : (byte)0);
        if (_handle.IsInvalid) throw new BaleCoreException("rail model create failed");
    }

    public RailSlotLayout Layout { get; }

    /// <summary>Items, Explore all included.</summary>
    public int Count => State().Count;

    /// <summary>Explore all's index, or null without one.</summary>
    public int? ExploreAllIndex => State().ExploreAllIndex is var index and >= 0 ? index : null;

    public int Focus => State().Focus;

    /// <summary>The focused item's slot at the current offset (0 … visible − 1).</summary>
    public int Slot => State().Slot;

    /// <summary>The whole-slot offset the row stands at (or is animating to).</summary>
    public double Offset => State().Offset;

    /// <summary>The exact extent: side inset + count × pitch + trailing inset.</summary>
    public double Extent => State().Extent;

    public double MaxOffset => State().MaxOffset;
    public double Pitch => State().Pitch;
    public double CardWidth => State().CardWidth;
    public double CardHeight => State().CardHeight;

    /// <summary>Card views the row needs at most at any offset: the cards that can intersect the canvas plus one ahead.</summary>
    public int PoolSize => State().PoolSize;

    /// <summary>An item's left edge in the row's content; on screen it is at <c>X(i) − offset</c>.</summary>
    public double X(int index) => BaleCoreRail.bale_core_rail_model_x(_handle, index);

    /// <summary>The offset that shows <paramref name="index"/> in <paramref name="slot"/> where the row allows, without moving focus.</summary>
    public double OffsetFor(int index, int slot) => BaleCoreRail.bale_core_rail_model_offset_for(_handle, index, slot);

    /// <summary>Enter at <paramref name="index"/> (clamped) in <paramref name="slot"/> where the row allows (§6.7 rule 4); returns the offset.</summary>
    public double FocusAt(int index, int slot) => BaleCoreRail.bale_core_rail_model_focus_at(_handle, index, slot);

    /// <summary>Enter at a resolved focus-memory position (<see cref="FocusMemory.ResolveItem"/>).</summary>
    public double FocusAt(FocusMemoryPosition position) => FocusAt(position.Index, position.Slot);

    /// <summary>Focus <paramref name="index"/> from the current offset, scrolling the least that shows it (a reveal).</summary>
    public double FocusIndex(int index) => BaleCoreRail.bale_core_rail_model_focus_index(_handle, index);

    /// <summary>Left (<paramref name="direction"/> &lt; 0) or Right (&gt; 0) from the current state; an edge stop moves nothing.</summary>
    public unsafe RailStep Step(int direction)
    {
        int index;
        double offset;
        return BaleCoreRail.bale_core_rail_model_step(_handle, direction, &index, &offset) != 0
            ? new(true, index, offset)
            : RailStep.Edge;
    }

    /// <summary>The row's items changed: focus clamps to the new end, the offset snaps into range and keeps focus shown.</summary>
    public void SetCount(int cards, bool exploreAll) =>
        BaleCoreRail.bale_core_rail_model_set_count(_handle, cards, exploreAll ? (byte)1 : (byte)0);

    /// <summary>The windows at <paramref name="offset"/>, or at the model's own offset.</summary>
    public unsafe RailWindows Windows(double? offset = null)
    {
        NativeRailWindows windows;
        return BaleCoreRail.bale_core_rail_model_windows(_handle, offset ?? double.NaN, &windows) != 0
            ? new(windows.Visible.ToWindow(), windows.OnScreen.ToWindow(), windows.WithEdges.ToWindow(), windows.Prefetch.ToWindow())
            : throw new BaleCoreException("rail model windows failed");
    }

    public void Dispose() => _handle.Dispose();

    private unsafe NativeRailState State()
    {
        NativeRailState state;
        return BaleCoreRail.bale_core_rail_model_state(_handle, &state) != 0
            ? state
            : throw new BaleCoreException("rail model state failed");
    }
}
