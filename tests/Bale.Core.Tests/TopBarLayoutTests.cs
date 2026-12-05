using Bale.Core.Browse;
using Bale.Core.Layout;

namespace Bale.Core.Tests;

public class TopBarLayoutTests
{
    [Fact]
    public void SearchAndHomePrecedeLibrariesAndFixedTrailingTabs()
    {
        var tabs = new[]
        {
            TopBarLayout.Destination("calendar", null), TopBarLayout.Destination(null, LibraryTabType.Series),
            TopBarLayout.Destination("search", null), TopBarLayout.Destination(null, null),
            TopBarLayout.Destination("foryou", null), TopBarLayout.Destination(null, LibraryTabType.Movies),
        };
        Assert.Equal([TopBarTab.Search, TopBarTab.Home, TopBarTab.Movies, TopBarTab.Series,
            TopBarTab.ForYou, TopBarTab.Calendar], tabs.Order());
    }

    [Fact]
    public void AMenuCanKeepTheBarBrightWhileNoTabIsExpanded()
    {
        Assert.Equal(new TopBarTabState(true, false, 0.90, 1),
            TopBarTabState.Resolve(TopBarTab.Home, TopBarTab.Home, null, barFocused: true));
        Assert.Equal(new TopBarTabState(false, false, 0.35, 0.35),
            TopBarTabState.Resolve(TopBarTab.Search, TopBarTab.Home, null, barFocused: false));
        Assert.Equal(new TopBarTabState(false, true, 0.70, 1),
            TopBarTabState.Resolve(TopBarTab.Search, TopBarTab.Home, TopBarTab.Search, barFocused: true));
    }

    [Fact]
    public void XboxMarkMovesFromTheIconInkToTheLabel()
    {
        var tokens = LayoutTokens.Xbox;
        Assert.Equal(6, TopBarLayout.IconInset(tokens));
        Assert.Equal(28, TopBarLayout.Width(tokens, expanded: false, labelWidth: 51));
        Assert.Equal(91, TopBarLayout.Width(tokens, expanded: true, labelWidth: 51));
        var icon = TopBarLayout.Mark(tokens, expanded: false, labelWidth: 51);
        Assert.Equal(8.666667, icon.X, 6);
        Assert.Equal(23.583333, icon.Y, 6);
        Assert.Equal(10.666667, icon.Width, 6);
        var label = TopBarLayout.Mark(tokens, expanded: true, labelWidth: 51);
        Assert.Equal(28, label.X);
        Assert.Equal(22.432617, label.Y, 6);
        Assert.Equal(51, label.Width);
        Assert.Equal(1.5, label.Height);
    }
}
