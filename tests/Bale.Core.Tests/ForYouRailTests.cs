using System.Globalization;
using System.Xml.Linq;
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;

namespace Bale.Core.Tests;

/// <summary>For You's v1 feed on the Rust rail model (docs/rust-port.md, "Rail model (phase 6: Calendar and For You)").</summary>
public class ForYouRailTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static MediaRow Row(CardShape shape) => new("row", "Row", "recently_added", false, shape,
        Enumerable.Range(0, 20).Select(i => new MediaCard("c" + i, "movie", "Title", "2024", null, null, null, null, null,
            null, null, null, null, [], null, null, null)).ToList());

    [Theory]
    [InlineData(CardShape.Poster, 88, 132, 108, 8)]
    [InlineData(CardShape.Landscape, 180, 101.25, 200, 4)]
    public void ForYouV1RowsKeepTheirCardSizeAndPitchAndSnapTheFinalWholeSlot_FR_8(
        CardShape shape, double width, double height, double pitch, int visible)
    {
        var row = new RowView(Row(shape), useSlotLayout: false);
        var layout = row.SlotLayout;
        Assert.True(row.FixedCards);
        // The same card sizes the stock list drew (RowView.CardWidth/CardHeight), on its 48 epx start and 20 epx gap.
        Assert.Equal((row.CardWidth, row.CardHeight), (layout.CardWidth, layout.CardHeight));
        Assert.Equal((width, height, pitch, visible, 48d), (layout.CardWidth, layout.CardHeight, layout.Pitch, layout.VisibleSlots, layout.SideInset));
        using var rail = new RailModel(layout, 20, exploreAll: false);
        Assert.Equal((20 - visible) * pitch, rail.FocusAt(19, visible - 1));
        Assert.Equal(layout.CanvasWidth + rail.Offset, rail.Extent);
    }

    [Fact]
    public void SlotRowsAreUnchanged()
    {
        var row = new RowView(Row(CardShape.Poster));
        Assert.False(row.FixedCards);
        Assert.Same(RailSlotLayout.HomePoster, row.SlotLayout);
        Assert.Same(RailSlotLayout.HomeLandscape, new RowView(Row(CardShape.Landscape)).SlotLayout);
    }

    [Fact]
    public void ForYouRailNumbersAreTheConfiguredXamlOnes()
    {
        var skyline = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "xbox-xaml", "Themes", "Skyline.xaml"));
        string Token(string key) => skyline.Root!.Elements().Single(e => (string?)e.Attribute(Xaml + "Key") == key).Value;
        var inset = HomeRowVirtualization.ForYouRailInset.ToString(CultureInfo.InvariantCulture);
        Assert.StartsWith(inset + ",", Token("SkylineBrowseRailInset"));
        Assert.Equal(inset, Token("SkylineBrowseRailInset").Split(',')[2]);
        Assert.Equal($"0,0,{HomeRowVirtualization.CardGap.ToString(CultureInfo.InvariantCulture)},0", Token("SkylineCardItemGap"));
        // The focus headroom never widens the 48 epx sides, so the list's padding (the rail view's start) is the inset.
        foreach (var shape in new[] { CardShape.Poster, CardShape.Landscape })
        {
            var layout = new RowView(Row(shape), useSlotLayout: false).SlotLayout;
            var (padding, _) = CardRailMetrics.Layout(layout.CardWidth, layout.CardHeight, new RailInsets(48, 7, 48, 7));
            Assert.Equal(layout.SideInset, padding.Left);
        }
    }

    [Fact]
    public void EveryBrowseRowDrawsFromTheRailModel()
    {
        var page = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "BrowsePage.xaml.cs"));
        Assert.Contains("shelf.UseModelView(LayoutV2.Enabled ? LayoutV2.LandingSlots(row.Row.Shape) : row.SlotLayout);", page);
        Assert.Contains("else if (!row.FixedCards && shelf.SlotListStyle is { } slotStyle)", page);
    }
}
