using System.Xml.Linq;

namespace Bale.Core.Tests;

public sealed class TopMenuDropdownWiringTests
{
    private static readonly XNamespace Ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    private static string Source(params string[] path) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "xbox-src", .. path]));

    private static XDocument Markup(params string[] path) =>
        XDocument.Load(Path.Combine([AppContext.BaseDirectory, "xbox-xaml", .. path]));

    [Fact]
    public void ForYouLayoutAndFocusOrderMatchTheTvOsRows()
    {
        var rows = Markup("Views", "ForYouSelector.xaml").Descendants(Ui + "Button").ToArray();
        Assert.Equal(["watchlist", "favorites", "recommendations"], rows.Select(row => (string?)row.Attribute("Tag")));
        Assert.All(rows, row => Assert.Single(row.Descendants(Ui + "PathIcon")));

        var source = Source("Views", "ForYouSelector.xaml.cs");
        Assert.Contains("EntryTarget => WatchlistRow;", source);
        Assert.Contains("FocusEntry() => EntryTarget.Focus(", source);
        Assert.Contains("Rows => [WatchlistRow, FavoritesRow, RecommendationsRow];", source);
    }

    [Fact]
    public void DropdownsFloatOverContentWithoutADarkeningLayer()
    {
        var root = Markup("ShellPage.xaml").Descendants(Ui + "Grid")
            .Single(grid => (string?)grid.Attribute(Xaml + "Name") == "Root");
        Assert.DoesNotContain(root.Elements(), layer => (string?)layer.Attribute(Xaml + "Name") == "PanelScrim");
        var theme = Markup("Themes", "Skyline.xaml");
        Assert.DoesNotContain(theme.Root!.Elements(), resource => (string?)resource.Attribute(Xaml + "Key") == "SkylineScrimDropdown");
        Assert.All(new[] { "ShellPage.xaml.cs", "ShellPage.ForYou.cs", "ShellPage.Library.cs" },
            file => Assert.DoesNotContain("PanelScrim", Source(file)));
    }

    [Fact]
    public void BothMenusWireTheTvOsTransitionForOpeningAndClosing()
    {
        var motion = Source("Controls", "TopMenuPanelMotion.cs");
        Assert.Contains("RestingScale = 0.96;", motion);
        Assert.Contains("TransitionDuration = TimeSpan.FromMilliseconds(120);", motion);
        Assert.Contains("Duration = new Duration(TransitionDuration)", motion);
        Assert.Contains("EasingMode = EasingMode.EaseOut", motion);
        Assert.Contains("nameof(UIElement.Opacity), opacity, open ? 1 : 0", motion);
        Assert.Contains("nameof(ScaleTransform.ScaleX), scale, open ? 1 : RestingScale", motion);
        Assert.Contains("nameof(ScaleTransform.ScaleY), scale, open ? 1 : RestingScale", motion);
        Assert.Contains("panel.IsEnabled = open;", motion);

        var shell = Source("ShellPage.xaml.cs");
        Assert.Contains("new TopMenuPanelMotion(LibraryMenu, LibraryPanel, LibrarySectionPanel)", shell);
        Assert.Contains("new TopMenuPanelMotion(ForYouPanel, ForYouPanel)", shell);
        Assert.Contains("_libraryMenu.Close();", shell);
        Assert.Contains("_forYouMenu.Close();", shell);
        Assert.Contains("_libraryMenu.Open(centerX", Source("ShellPage.Library.cs"));
        Assert.Contains("_forYouMenu.Open(centerX", Source("ShellPage.ForYou.cs"));
    }

    [Fact]
    public void MultipleLibrariesShowBothColumnsAtOpen()
    {
        var library = Source("ShellPage.Library.cs");
        Assert.Contains("LibrarySectionPanel.Visibility = single ? Visibility.Collapsed : Visibility.Visible;", library);
        Assert.Contains("AnchorLibraryFlyout(target);", library);
        Assert.Contains("Interval = TimeSpan.FromMilliseconds(150)", library);
    }
}
