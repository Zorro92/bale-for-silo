using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Bale.Xbox;

public sealed partial class DetailPage
{
    private EpisodeView? RoutedEpisodeReplacement(IReadOnlyList<EpisodeView> views)
    {
        if (_episodesRail.ItemAtSource(FocusManager.GetFocusedElement() as DependencyObject) is not EpisodeView previous)
            return null;
        var same = views.FirstOrDefault(view => view.Episode.ContentId == previous.Episode.ContentId);
        if (same is not null) return same;

        var index = RouterReplacementIndex(FocusMap.Episodes, views.Count, Episodes.Items.IndexOf(previous));
        return index >= 0 ? views[index] : null;
    }

    private static int RouterReplacementIndex(string zoneId, int count, int previousIndex)
    {
        var zone = new FocusZone(zoneId, count);
        var map = new FocusMap([zone], FocusBackDestination.Pop);
        return FocusRouter.Route(map, new FocusAddress(zoneId, previousIndex), FocusInput.ItemRemoved).Target?.Item ?? -1;
    }

    internal FocusRoute? RouteFocus(DependencyObject? source, XamlFocusRouter.Input input)
    {
        var readingSynopsis = SynopsisReader.IsOpen;
        // The reader owns the direction keys for text scrolling. System Back still routes through the map.
        if (readingSynopsis && input.Key != FocusInput.Back) return null;
        var synopsis = FocusableSynopsis is { } button
            ? XamlFocusRouter.Controls(FocusMap.Synopsis, [button], focus: _ => RestoreSynopsisFocus()) : null;
        var hero = XamlFocusRouter.Controls(FocusMap.Actions, Actions.Items.OfType<Control>(),
            remembered: HeroEntry(), named: PlayButton, focus: control => FocusAction(control, FocusState.Keyboard));
        var sections = new List<XamlFocusRouter.Binding>();
        XamlFocusRouter.Binding? seasons = null;
        XamlFocusRouter.Binding? episodes = null;
        if (EpisodesSection.Visibility == Visibility.Visible)
        {
            seasons = XamlFocusRouter.RailZone(FocusMap.Seasons, _seasonsRail, selected: _selectedTab);
            var nextUp = Episodes.Items.OfType<EpisodeView>().FirstOrDefault(view => view.Episode.ContentId == _playEpisode?.ContentId);
            episodes = XamlFocusRouter.RailZone(FocusMap.Episodes, _episodesRail, named: nextUp);
        }

        // Collections can change position when it loads. Read the same ordering the XAML panel presents.
        foreach (var child in SupportingSections.Children)
        {
            if (child is not FrameworkElement { Visibility: Visibility.Visible }) continue;
            if (ReferenceEquals(child, CastSection)) sections.Add(XamlFocusRouter.RailZone("cast", _castRail));
            else if (ReferenceEquals(child, TrailersSection)) sections.Add(XamlFocusRouter.RailZone("trailers", _trailersRail));
            else if (ReferenceEquals(child, CollectionsSection)) sections.Add(XamlFocusRouter.RailZone("collections", _collectionsRail));
            else if (ReferenceEquals(child, SimilarSection)) sections.Add(XamlFocusRouter.RailZone("similar", _similarRail));
            else if (ReferenceEquals(child, DetailsSection)) sections.Add(XamlFocusRouter.Controls("facts", [DetailsSection]));
        }
        if (ErrorPanel.Visibility == Visibility.Visible) sections.Add(XamlFocusRouter.Controls("retry", [RetryButton]));

        var bindings = new List<XamlFocusRouter.Binding> { hero };
        if (synopsis is not null) bindings.Add(synopsis);
        if (seasons is not null) bindings.Add(seasons);
        if (episodes is not null) bindings.Add(episodes);
        bindings.AddRange(sections);

        var overlay = readingSynopsis ? SynopsisReader.RouterActions()
            : _cardMenu.RouterOverlay() ?? (SelectorMenu.IsOpen ? SelectorMenu.RouterZone()
                : MorePopover.IsOpen ? MorePopover.RouterZone() : null);
        var map = FocusMap.Detail(hero.Zone, sections.Select(binding => binding.Zone), seasons?.Zone, episodes?.Zone,
            hasSynopsis: synopsis is not null)
            with
            {
                Overlay = overlay is null ? null : new FocusOverlay(overlay.Zone, CapturesDirections: !readingSynopsis)
                {
                    ReturnTo = readingSynopsis ? new FocusAddress(FocusMap.Synopsis, 0) : null,
                },
            };
        var fromEpisode = episodes?.Address(source);
        var route = XamlFocusRouter.Apply(map, bindings, source, input, overlay,
            closeOverlay: () => { if (!CardMenuHost.CloseActive()) OnBack(); },
            onDirection: () => _focusGeneration++,
            closeForRestore: SynopsisReader.Hide);
        // The frame routes Left/Right before the episode list sees the key, so Rail.EdgeReached never fires here:
        // Left on the first episode or Right on the last continues into the neighbouring season.
        if (route is { } stopped && episodes is not null
            && FocusRouter.EdgeStep(stopped, fromEpisode, episodes.Zone.Count, input.Key) is var step and not 0)
            _ = StepSeasonAsync(step);
        return route;
    }
}
