// The C# original, before the Rust port (docs/rust-port.md, "Rail model (phase 1)"), for differential tests only.
using Bale.Core.Browse;

namespace Bale.Core.Tests.Reference;

/// <summary>Cards intersecting a horizontal viewport, plus one slot ahead of its trailing edge.</summary>
internal readonly record struct ArtworkWindow(int Start, int End)
{
    public static ArtworkWindow ForRail(RailSlotLayout layout, int count, double offset, double viewportWidth)
    {
        if (count <= 0 || viewportWidth <= 0) return default;
        var left = Math.Max(0, offset) - layout.SideInset;
        var start = Math.Clamp((int)Math.Floor((left - layout.CardWidth) / layout.Pitch) + 1, 0, count);
        var end = Math.Clamp((int)Math.Ceiling((left + viewportWidth) / layout.Pitch) + 1, start, count);
        return new(start, end);
    }
}
