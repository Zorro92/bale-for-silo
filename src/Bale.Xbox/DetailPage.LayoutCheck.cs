#if DEBUG_SERVER
using Bale.Core.Layout;
using Bale.Xbox.Controls;
using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls.Primitives;

namespace Bale.Xbox;

public sealed partial class DetailPage
{
    /// <summary>
    /// The Detail elements bale-debug.sh layout-check measures (DebugServer.LayoutCheck.cs), or null outside layout v2 or
    /// before the item has loaded. A series is the page with season tabs; its first row is the tabs and its episodes.
    /// </summary>
    internal DebugLayoutCheckParts? DebugLayoutCheckParts()
    {
        if (!UsesLayoutV2 || _detail is null) return null;
        var sections = SupportingSections.Children.OfType<FrameworkElement>()
            .Where(section => section.Visibility == Visibility.Visible).ToList();
        var buttons = new List<(string Name, ButtonBase Button)> { ("Play", PlayButton), ("Restart", StartOverButton) };
        if (_v2Trailer is { } trailer) buttons.Add(("Trailer", trailer));
        buttons.Add(("Watchlist", WatchlistButton));
        buttons.Add(("More", MoreButton));
        buttons.RemoveAll(entry => entry.Button.Visibility != Visibility.Visible);

        if (EpisodesSection.Visibility == Visibility.Visible)
        {
            var firstTab = DebugServer.Descendants(Seasons).OfType<ToggleButton>()
                .Where(tab => tab.Visibility == Visibility.Visible)
                .OrderBy(tab => DebugServer.LeftOf(tab)).FirstOrDefault();
            var following = sections.FirstOrDefault();
            return new(LayoutCheckPage.DetailSeries, (FrameworkElement?)firstTab ?? SeasonBand, EpisodesSectionRail,
                LayoutCardShape.Wide, following, following is null ? null : SectionName(following), Actions, buttons);
        }

        var first = sections.FirstOrDefault();
        var next = sections.Skip(1).FirstOrDefault();
        var rail = first as MediaRail;
        LayoutCardShape? shape = first switch
        {
            _ when ReferenceEquals(first, CastSection) => LayoutCardShape.Cast,
            _ when ReferenceEquals(first, TrailersSection) => LayoutCardShape.Wide,
            MediaRail => LayoutCardShape.Poster, // Similar and Collections
            _ => null,
        };
        var heading = rail is null ? first : DebugServer.Named(rail, "HeaderTitle");
        return new(LayoutCheckPage.DetailMovie, heading, rail, shape, next, next is null ? null : SectionName(next),
            Actions, buttons);
    }

    private string SectionName(FrameworkElement section) =>
        section is MediaRail { Title: { Length: > 0 } title } ? title : section.Name;
}
#endif
