using Bale.Core.Browse;

namespace Bale.Core.Tests;

public sealed class ArtworkWindowTests
{
    [Fact]
    public void LoadsVisibleCardsIncludingEdgeHintsAndOneSlotAhead()
    {
        var layout = RailSlotLayout.HomeLandscape;
        Assert.Equal(new ArtworkWindow(0, 6), ArtworkWindow.ForRail(layout, 20, 0, 960));
        Assert.Equal(new ArtworkWindow(2, 9), ArtworkWindow.ForRail(layout, 20, 3 * layout.Pitch, 960));
        Assert.Equal(new ArtworkWindow(15, 20), ArtworkWindow.ForRail(layout, 20, layout.MaxOffset(20), 960));
    }

    [Fact]
    public void IgnoresUnmeasuredRailsAndClampsShortRows()
    {
        var layout = RailSlotLayout.HomePoster;
        Assert.Equal(default, ArtworkWindow.ForRail(layout, 20, 0, 0));
        Assert.Equal(new ArtworkWindow(0, 2), ArtworkWindow.ForRail(layout, 2, 0, 960));
        Assert.Equal(new ArtworkWindow(0, 10), ArtworkWindow.ForRail(layout, 20, 0, 960));
    }
}
