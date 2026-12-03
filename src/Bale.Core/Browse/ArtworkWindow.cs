using Bale.Core.Native;

namespace Bale.Core.Browse;

/// <summary>Cards intersecting a horizontal viewport, plus one slot ahead of its trailing edge (Rust: rail/artwork.rs).</summary>
public readonly record struct ArtworkWindow(int Start, int End)
{
    public static unsafe ArtworkWindow ForRail(RailSlotLayout layout, int count, double offset, double viewportWidth)
    {
        var native = NativeSlotLayout.From(layout);
        return BaleCoreRail.bale_core_rail_artwork_window(&native, count, offset, viewportWidth).ToWindow();
    }
}
