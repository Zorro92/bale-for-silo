using System.Globalization;
using System.Xml.Linq;
using Bale.Core.Detail;

namespace Bale.Core.Tests;

/// <summary>
/// Opacity, focus routing (Up/Down/Back), backstack cleanup, layout clearance and wiring checks for
/// the dimmed ShellPage top bar on Detail pages (debug preview switch detail-topbar=off|dim).
/// </summary>
public sealed class DetailTopBarTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string XboxSrcRoot = Path.Combine(AppContext.BaseDirectory, "xbox-src");
    private static readonly string XboxXamlRoot = Path.Combine(AppContext.BaseDirectory, "xbox-xaml");

    [Theory]
    [InlineData(false, false, DetailTopBarPolicy.LandingDimOpacity)]
    [InlineData(false, true, DetailTopBarPolicy.FocusedOpacity)]
    [InlineData(true, false, DetailTopBarPolicy.DetailDimOpacity)]
    [InlineData(true, true, DetailTopBarPolicy.FocusedOpacity)]
    public void OpacityDimsToFiftyPercentOnDetailAndRisesToFullOnFocus(bool isDetail, bool inTopBar, double expected)
    {
        Assert.Equal(expected, DetailTopBarPolicy.Opacity(isDetail, inTopBar));
        Assert.InRange(DetailTopBarPolicy.DetailDimOpacity, 0.45, 0.55);
    }

    [Fact]
    public void UpFromTopDetailRowEntersTopBarOnlyWhenVisibleAndNoModalIsOpen()
    {
        Assert.Equal(DetailTopBarUpAction.EnterTopBar, DetailTopBarPolicy.OnUpFromTopDetailRow(topBarVisible: true, modalOpen: false));
        Assert.Equal(DetailTopBarUpAction.StayInDetail, DetailTopBarPolicy.OnUpFromTopDetailRow(topBarVisible: false, modalOpen: false));
        Assert.Equal(DetailTopBarUpAction.StayInDetail, DetailTopBarPolicy.OnUpFromTopDetailRow(topBarVisible: true, modalOpen: true));
    }

    [Fact]
    public void DownFromTopBarOpensMenusOrReturnsToDetailHero()
    {
        Assert.Equal(DetailTopBarDownAction.OpenProfileMenu, DetailTopBarPolicy.OnDownFromTopBar(isAvatar: true, hasCascadeMenu: false, onDetailPage: true));
        Assert.Equal(DetailTopBarDownAction.OpenCascadeMenu, DetailTopBarPolicy.OnDownFromTopBar(isAvatar: false, hasCascadeMenu: true, onDetailPage: true));
        Assert.Equal(DetailTopBarDownAction.ReturnToDetailHero, DetailTopBarPolicy.OnDownFromTopBar(isAvatar: false, hasCascadeMenu: false, onDetailPage: true));
        Assert.Equal(DetailTopBarDownAction.FocusShellContent, DetailTopBarPolicy.OnDownFromTopBar(isAvatar: false, hasCascadeMenu: false, onDetailPage: false));
    }

    [Fact]
    public void BackOnDetailDismissesMenusThenReturnsFocusToHeroBeforeLeavingDetail()
    {
        Assert.Equal(DetailTopBarBackAction.DismissSignOut,
            DetailTopBarPolicy.OnBackOnDetail(signOutOpen: true, profileMenuOpen: true, cascadeOpen: true, focusInTopBar: true));
        Assert.Equal(DetailTopBarBackAction.DismissProfileMenu,
            DetailTopBarPolicy.OnBackOnDetail(signOutOpen: false, profileMenuOpen: true, cascadeOpen: true, focusInTopBar: true));
        Assert.Equal(DetailTopBarBackAction.DismissCascade,
            DetailTopBarPolicy.OnBackOnDetail(signOutOpen: false, profileMenuOpen: false, cascadeOpen: true, focusInTopBar: true));
        Assert.Equal(DetailTopBarBackAction.ReturnToDetailHero,
            DetailTopBarPolicy.OnBackOnDetail(signOutOpen: false, profileMenuOpen: false, cascadeOpen: false, focusInTopBar: true));
        Assert.Equal(DetailTopBarBackAction.PassToDetailPage,
            DetailTopBarPolicy.OnBackOnDetail(signOutOpen: false, profileMenuOpen: false, cascadeOpen: false, focusInTopBar: false));
    }

    [Fact]
    public void BackStackTrimCountRemovesOnlyDetailEntriesDirectlyAboveShell()
    {
        Assert.Equal(0, DetailTopBarPolicy.BackStackTrimCount([]));
        Assert.Equal(0, DetailTopBarPolicy.BackStackTrimCount([DetailTopBarRouteKind.Shell]));
        Assert.Equal(1, DetailTopBarPolicy.BackStackTrimCount([DetailTopBarRouteKind.Shell, DetailTopBarRouteKind.Detail]));
        Assert.Equal(2, DetailTopBarPolicy.BackStackTrimCount([DetailTopBarRouteKind.Shell, DetailTopBarRouteKind.Detail, DetailTopBarRouteKind.Detail]));
        Assert.Equal(0, DetailTopBarPolicy.BackStackTrimCount([DetailTopBarRouteKind.Other, DetailTopBarRouteKind.Detail]));
        Assert.Equal(0, DetailTopBarPolicy.BackStackTrimCount([DetailTopBarRouteKind.Shell, DetailTopBarRouteKind.Detail, DetailTopBarRouteKind.Other]));
    }

    [Fact]
    public void DimmedTopBarLayoutClearsBarWithoutPushingSeriesEpisodeRailPastSafeLine()
    {
        var theme = XDocument.Load(Path.Combine(XboxXamlRoot, "Themes", "Skyline.xaml"));
        double Metric(string key) => double.Parse(
            theme.Root!.Elements().Single(e => (string?)e.Attribute(Xaml + "Key") == key).Value,
            CultureInfo.InvariantCulture);

        var barTop = Metric("SkylineBarTop");
        var barHeight = Metric("SkylineBarHeight");
        Assert.Equal(DetailTopBarPolicy.TopBarBottom, barTop + barHeight);

        // Movie & Request Detail: 68 epx hero top leaves 8 epx clear below the 60 epx bar bottom.
        Assert.True(DetailTopBarPolicy.MovieHeroTopInset > DetailTopBarPolicy.TopBarBottom);
        Assert.Equal(8.0, DetailTopBarPolicy.MovieHeroTopInset - DetailTopBarPolicy.TopBarBottom);

        // Series Detail: 64 epx hero top leaves 4 epx clear below the 60 epx bar bottom.
        Assert.True(DetailTopBarPolicy.SeriesHeroTopInset > DetailTopBarPolicy.TopBarBottom);
        Assert.Equal(4.0, DetailTopBarPolicy.SeriesHeroTopInset - DetailTopBarPolicy.TopBarBottom);

        // Series TitleSlot (61 epx) fits 1-line title (39.6) + 2 gap + 1-line episode subtitle (18.9) = 60.5 epx.
        Assert.True(DetailTopBarPolicy.SeriesTitleSlotHeight >= 39.6 + 2.0 + 18.9);

        // Series Synopsis (48 epx) fits 3 lines at LineHeight 15.1 = 45.3 epx.
        Assert.True(DetailTopBarPolicy.SeriesSynopsisHeight >= 3 * 15.1);

        // Net vertical shift vs default Series hero (top 37, title 80, synopsis 56) is 0 epx, preserving the 513 epx fit.
        var defaultSeriesTop = double.Parse(
            theme.Root!.Elements().Single(e => (string?)e.Attribute(Xaml + "Key") == "SkylineDetailSeriesHeroInset").Value.Split(',')[1],
            CultureInfo.InvariantCulture);
        var netDelta = (DetailTopBarPolicy.SeriesHeroTopInset - defaultSeriesTop)
            + (DetailTopBarPolicy.SeriesTitleSlotHeight - 80.0)
            + (DetailTopBarPolicy.SeriesSynopsisHeight - 56.0);
        Assert.Equal(0.0, netDelta);
    }

    [Fact]
    public void XboxPagesWireDetailTopBarFocusAndBackRouting()
    {
        var app = File.ReadAllText(Path.Combine(XboxSrcRoot, "App.xaml.cs"));
        var detailSections = File.ReadAllText(Path.Combine(XboxSrcRoot, "DetailPage.Sections.cs"));
        var detailPage = File.ReadAllText(Path.Combine(XboxSrcRoot, "DetailPage.xaml.cs"));
        var requestDetail = File.ReadAllText(Path.Combine(XboxSrcRoot, "RequestDetailPage.xaml.cs"));
        var detailChrome = File.ReadAllText(Path.Combine(XboxSrcRoot, "ShellPage.DetailChrome.cs"));
        var pageFrame = File.ReadAllText(Path.Combine(XboxXamlRoot, "Services", "PageFrame.xaml"));

        Assert.Contains("ShellPage.TryHandleDetailChromeBack(frame.Content)", app);
        Assert.Contains("ShellPage.TryFocusDetailTopBar(modalOpen: SelectorMenu.IsOpen || MorePopover.IsOpen)", detailSections);
        Assert.Contains("internal void FocusHeroFromTopBar()", detailPage);
        Assert.Contains("FocusAction(HeroEntry(), FocusState.Keyboard)", detailPage);
        Assert.Contains("ShellPage.TryFocusDetailTopBar(modalOpen: false)", requestDetail);
        Assert.Contains("internal void FocusHeroFromTopBar()", requestDetail);
        Assert.Contains("DebugLayoutPreview.UseDimDetailTopBar", detailChrome);
        Assert.Contains("ChromeOverlay", pageFrame);

        // PageFrame.OnNavigated sets Canvas.SetZIndex(incoming, 1); ChromeOverlay must stay strictly above it.
        var pageFrameDoc = XDocument.Parse(pageFrame);
        var overlay = pageFrameDoc.Descendants().Single(e => (string?)e.Attribute(Xaml + "Name") == "ChromeOverlay");
        var zIndex = int.Parse((string)overlay.Attribute("Canvas.ZIndex")!, CultureInfo.InvariantCulture);
        Assert.True(zIndex > 1, $"ChromeOverlay Canvas.ZIndex ({zIndex}) must exceed PageFrame's incoming slot ZIndex (1).");
    }
}
