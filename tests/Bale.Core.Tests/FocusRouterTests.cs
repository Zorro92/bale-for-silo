using Bale.Core.Browse;

namespace Bale.Core.Tests;

public class FocusRouterTests
{
    private static FocusZone Rail(string id, int count = 5, int? remembered = null) =>
        new(id, count, FocusEntryRule.Remembered) { Remembered = remembered };

    private static FocusMap Home(params FocusZone[] rows) =>
        FocusMap.Landing(new("bar", 4) { Selected = 1 }, rows, home: true);

    private static FocusRoute Key(FocusMap map, string zone, int item, FocusInput input) =>
        FocusRouter.Route(map, new(zone, item), input);

    private static void Moves(FocusRoute route, string zone, int item) =>
        Assert.Equal(new FocusRoute(FocusRouteKind.Move, new FocusAddress(zone, item)), route);

    [Fact]
    public void EpisodeRailEdgesStepTheSeasonOnlyWhereTheRouterStops()
    {
        var episodes = new FocusZone(FocusMap.Episodes, 10, FocusEntryRule.Remembered);
        var map = FocusMap.Detail(new(FocusMap.Actions, 3), [], new(FocusMap.Seasons, 3), episodes);
        int Step(int item, FocusInput input) =>
            FocusRouter.EdgeStep(Key(map, FocusMap.Episodes, item, input), new(FocusMap.Episodes, item), episodes.Count, input);

        Assert.Equal(-1, Step(0, FocusInput.Left));
        Assert.Equal(1, Step(9, FocusInput.Right));
        Assert.Equal(0, Step(0, FocusInput.Right));
        Assert.Equal(0, Step(9, FocusInput.Left));
        Assert.Equal(0, Step(4, FocusInput.Left));
        Assert.Equal(0, Step(0, FocusInput.Up));
        Assert.Equal(0, FocusRouter.EdgeStep(default, null, 10, FocusInput.Left));
        Assert.Equal(0, FocusRouter.EdgeStep(default, new(FocusMap.Episodes, 0), 0, FocusInput.Left));
    }

    [Fact]
    public void LandingMovesBetweenRowsByEntryRuleAndStopsHorizontallyAtBothEnds()
    {
        var map = Home(Rail("first"), Rail("empty", 0), Rail("last", remembered: 3));

        Assert.Equal(new[] { FocusMap.TopBar, "first", "empty", "last" }, map.Zones.Select(zone => zone.Id));
        Moves(Key(map, "first", 4, FocusInput.Down), "last", 3);
        Moves(Key(map, "last", 3, FocusInput.Up), "first", 0);
        Moves(Key(map, "first", 4, FocusInput.Up), FocusMap.TopBar, 1);
        Moves(Key(map, "first", 2, FocusInput.Left), "first", 1);
        Moves(Key(map, "first", 2, FocusInput.Right), "first", 3);
        Assert.Equal(FocusRouteKind.Stop, Key(map, "first", 0, FocusInput.Left).Kind);
        Assert.Equal(FocusRouteKind.Stop, Key(map, "last", 4, FocusInput.Right).Kind);
        Assert.Equal(FocusRouteKind.Stop, Key(map, "last", 4, FocusInput.Down).Kind);
        Assert.Equal(FocusRouteKind.Stop, Key(map, FocusMap.TopBar, 1, FocusInput.Up).Kind);
    }

    [Fact]
    public void LandingInfoBoxIsNeverAZoneSoUpFromTheFirstRowStillReachesTheTopBar()
    {
        var synopsis = new FocusZone(FocusMap.Synopsis, 1) { Down = FocusEdge.NextZone };
        var map = Home(synopsis, Rail("first"));

        Assert.Equal(new[] { FocusMap.TopBar, "first" }, map.Zones.Select(zone => zone.Id));
        Moves(Key(map, "first", 0, FocusInput.Up), FocusMap.TopBar, 1);
    }

    [Fact]
    public void GridMovesByExactColumnAndStopsBeforeMissingCellsInThePartialLastRow()
    {
        var grid = new FocusZone("grid", 14, FocusEntryRule.Remembered, FocusZoneLayout.Grid, 6)
        {
            Up = FocusEdge.NextZone,
            Down = FocusEdge.NextZone,
        };
        var map = new FocusMap([Rail("toolbar"), grid, Rail("footer")], FocusBackDestination.Pop);
        Moves(Key(map, "grid", 7, FocusInput.Down), "grid", 13);
        Moves(Key(map, "grid", 13, FocusInput.Up), "grid", 7);
        Moves(Key(map, "grid", 2, FocusInput.Up), "toolbar", 0);
        Assert.Equal(FocusRouteKind.Stop, Key(map, "grid", 8, FocusInput.Down).Kind);
        Assert.Equal(FocusRouteKind.Stop, Key(map, "grid", 13, FocusInput.Down).Kind);
        Assert.Equal(FocusRouteKind.Stop, Key(map, "grid", 6, FocusInput.Left).Kind);
        Assert.Equal(FocusRouteKind.Stop, Key(map, "grid", 5, FocusInput.Right).Kind);
    }

    [Fact]
    public void OnlyAnExplicitNamedHorizontalEdgeCanLeaveTheZone()
    {
        var grid = new FocusZone("grid", 13, FocusEntryRule.Remembered, FocusZoneLayout.Grid, 6)
        {
            Right = FocusEdge.Named("alphabet"),
            Remembered = 5,
        };
        var alphabet = new FocusZone("alphabet", 27, FocusEntryRule.Named, FocusZoneLayout.Vertical)
        {
            Left = FocusEdge.Named("grid"),
            NamedItem = 0,
        };
        var map = new FocusMap([grid, alphabet], FocusBackDestination.Pop);
        Moves(Key(map, "grid", 5, FocusInput.Right), "alphabet", 0);
        Moves(Key(map, "alphabet", 9, FocusInput.Left), "grid", 5);
        Moves(Key(map, "grid", 4, FocusInput.Right), "grid", 5);
    }

    [Theory]
    [InlineData("cast")]
    [InlineData("trailers")]
    [InlineData("collections")]
    public void MovieDetailStartsOnActionsAndMovesThroughTheDisplayedSections(string firstRow)
    {
        var actions = new FocusZone("hero", 5) { NamedItem = 1 };
        var map = FocusMap.Detail(actions, [Rail(firstRow, remembered: 4), Rail("facts", 1)]);
        Assert.Equal(new[] { FocusMap.Actions, firstRow, "facts" }, map.Zones.Select(zone => zone.Id));
        Moves(FocusRouter.Route(map, null, FocusInput.Open), FocusMap.Actions, 1);
        Moves(Key(map, FocusMap.Actions, 3, FocusInput.Down), firstRow, 4);
        Moves(Key(map, firstRow, 4, FocusInput.Up), FocusMap.Actions, 1);
        Assert.Equal(FocusRouteKind.Stop, Key(map, FocusMap.Actions, 2, FocusInput.Up).Kind);
        Assert.Equal(FocusRouteKind.Pop, Key(map, "facts", 0, FocusInput.Back).Kind);

        var remembered = FocusMap.Detail(actions with { Remembered = 3 }, [Rail(firstRow)]);
        Moves(Key(remembered, firstRow, 1, FocusInput.Up), FocusMap.Actions, 3);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DetailOnlyRoutesUpFromActionsWhenTheSynopsisIsTrimmed(bool hasSynopsis)
    {
        var actions = new FocusZone("hero", 5) { NamedItem = 0, Remembered = 3 };
        var map = FocusMap.Detail(actions, [Rail("cast")], hasSynopsis: hasSynopsis);
        Moves(FocusRouter.Route(map, null, FocusInput.Open), FocusMap.Actions, 3);
        for (var item = 0; item < actions.Count; item++)
        {
            var up = Key(map, FocusMap.Actions, item, FocusInput.Up);
            if (hasSynopsis) Moves(up, FocusMap.Synopsis, 0);
            else Assert.Equal(FocusRouteKind.Stop, up.Kind);
        }
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData(3, 3)]
    public void DetailSynopsisReturnsDownToTheRememberedActionOrPlay(int? remembered, int expected)
    {
        var actions = new FocusZone("hero", 5) { NamedItem = 0, Remembered = remembered };
        var map = FocusMap.Detail(actions, [], hasSynopsis: true);
        Moves(Key(map, FocusMap.Synopsis, 0, FocusInput.Down), FocusMap.Actions, expected);
        foreach (var input in new[] { FocusInput.Left, FocusInput.Right, FocusInput.Up })
            Assert.Equal(FocusRouteKind.Stop, Key(map, FocusMap.Synopsis, 0, input).Kind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BackFromTheReaderClosesItAndReturnsToTheSynopsisWhenStillAvailable(bool hasSynopsis)
    {
        var synopsis = new FocusAddress(FocusMap.Synopsis, 0);
        var map = FocusMap.Detail(new("hero", 2), [], hasSynopsis: hasSynopsis) with
        {
            Overlay = new FocusOverlay(new("dialog", 1), CapturesDirections: false) { ReturnTo = synopsis },
        };
        Assert.Equal(new FocusRoute(FocusRouteKind.CloseOverlay, hasSynopsis ? synopsis : null),
            Key(map, "dialog", 0, FocusInput.Back));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeriesAndRoutedEpisodesEnterSelectedSeasonAndRememberedOrNextUpEpisode(bool empty)
    {
        // Both routes resolve to the same map. An empty season has a band but no focusable episodes.
        var seasons = new FocusZone("season-band", 5) { Selected = 2, Remembered = 0 };
        var episodes = Rail("episode-rail", empty ? 0 : 7) with { NamedItem = 3 };
        var actions = new FocusZone("hero", 4);
        var map = FocusMap.Detail(actions, [Rail("cast")], seasons, episodes);
        Assert.Equal(new[] { FocusMap.Actions, FocusMap.Seasons, FocusMap.Episodes, "cast" }, map.Zones.Select(zone => zone.Id));
        Moves(Key(map, FocusMap.Actions, 3, FocusInput.Down), FocusMap.Seasons, 2);
        Moves(Key(map, FocusMap.Seasons, 2, FocusInput.Down), empty ? "cast" : FocusMap.Episodes, empty ? 0 : 3);
        Moves(Key(map, "cast", 0, FocusInput.Up), empty ? FocusMap.Seasons : FocusMap.Episodes, empty ? 2 : 3);

        if (!empty)
        {
            var visited = FocusMap.Detail(actions, [Rail("cast")], seasons, episodes with { Remembered = 6 });
            Moves(Key(visited, FocusMap.Seasons, 2, FocusInput.Down), FocusMap.Episodes, 6);
            Assert.Equal(FocusRouteKind.Stop, Key(visited, FocusMap.Episodes, 0, FocusInput.Left).Kind);
        }
    }

    [Fact]
    public void ContentDoesNotMoveOnRefreshUnlessTheFocusedItemDisappeared()
    {
        var map = Home(Rail("row", 3), Rail("empty", 0), Rail("next", remembered: 1));
        Assert.Equal(FocusRouteKind.Stop, Key(map, "row", 1, FocusInput.None).Kind);
        Moves(Key(map, "row", 1, FocusInput.ItemRemoved), "row", 1);
        Moves(Key(map, "row", 3, FocusInput.ItemRemoved), "row", 2);
        Moves(Key(map, "empty", 0, FocusInput.ItemRemoved), "next", 1);
    }

    [Fact]
    public void OnlyTheTopmostOverlayMovesUntilBackClosesIt()
    {
        var overlay = new FocusZone("dialog", 3, FocusEntryRule.Named, FocusZoneLayout.Vertical) { NamedItem = 1 };
        var map = Home(Rail("row")) with { Overlay = new FocusOverlay(overlay) };
        Moves(FocusRouter.Route(map, null, FocusInput.Open), "dialog", 1);
        Moves(Key(map, "dialog", 1, FocusInput.Down), "dialog", 2);
        Assert.Equal(FocusRouteKind.Stop, Key(map, "dialog", 2, FocusInput.Down).Kind);
        Assert.Equal(FocusRouteKind.Stop, Key(map, "dialog", 1, FocusInput.Right).Kind);
        Moves(Key(map, "row", 3, FocusInput.Right), "dialog", 1);
        Assert.Equal(FocusRouteKind.CloseOverlay, Key(map, "dialog", 2, FocusInput.Back).Kind);
        Assert.Equal(FocusRouteKind.CloseOverlay, Key(map, FocusMap.TopBar, 1, FocusInput.Back).Kind);
    }

    [Fact]
    public void AnOverlayCanNameAColumnHandoffWithoutMovingToThePage()
    {
        var column = new FocusZone("library", 3, Layout: FocusZoneLayout.Vertical)
        {
            Right = FocusEdge.Named("sections"),
        };
        var map = Home(Rail("row")) with { Overlay = new FocusOverlay(column) };
        var result = Key(map, "library", 1, FocusInput.Right);
        Assert.Equal(new FocusRoute(FocusRouteKind.NamedEdge, EdgeName: "sections"), result);
        Moves(Key(map, "library", 1, FocusInput.Down), "library", 2);
    }

    [Fact]
    public void BackClosesOneLayerThenReturnsToContentThenPopsOrGoesHomeOrExits()
    {
        var map = Home(Rail("first"), Rail("last")) with { RememberedContent = new("last", 4) };
        Moves(Key(map, FocusMap.TopBar, 1, FocusInput.Back), "last", 4);
        Assert.Equal(FocusRouteKind.Exit, Key(map, "last", 4, FocusInput.Back).Kind);
        var landing = FocusMap.Landing(new("bar", 3), [Rail("catalog")], home: false);
        Moves(Key(landing, FocusMap.TopBar, 2, FocusInput.Back), "catalog", 0);
        Assert.Equal(FocusRouteKind.Home, Key(landing, "catalog", 0, FocusInput.Back).Kind);
        Assert.Equal(FocusRouteKind.Home, Key(landing with { Zones = [landing.Zones[0]] }, FocusMap.TopBar, 2, FocusInput.Back).Kind);
        Assert.Equal(FocusRouteKind.Pop, Key(FocusMap.Detail(new("hero", 1), []), FocusMap.Actions, 0, FocusInput.Back).Kind);
    }

    [Fact]
    public void DownFromTheBarAndReturnRestoreExactContentUnlessDownEntersTheMenu()
    {
        var map = Home(Rail("first"), Rail("last")) with
        {
            RememberedContent = new("last", 4),
            MenuAnchorItem = 2,
            Overlay = new FocusOverlay(new FocusZone("preview", 3), CapturesDirections: false),
        };
        Assert.Equal(TimeSpan.FromMilliseconds(250), FocusRouter.TopBarMenuDwell);
        Assert.Equal(FocusRouteKind.EnterMenu, Key(map, FocusMap.TopBar, 2, FocusInput.Down).Kind);
        Assert.Equal(FocusRouteKind.CloseOverlay, Key(map, FocusMap.TopBar, 2, FocusInput.Back).Kind);
        Moves(Key(map, FocusMap.TopBar, 1, FocusInput.Down), "last", 4);
        Moves(FocusRouter.Route(map with { Overlay = null }, null, FocusInput.Restore), "last", 4);
        Moves(FocusRouter.Route(map with { Overlay = null, RememberedContent = null }, null, FocusInput.Restore), "first", 0);
    }

    [Theory]
    [InlineData(FocusInput.LeftShoulder)]
    [InlineData(FocusInput.RightShoulder)]
    [InlineData(FocusInput.LeftTrigger)]
    [InlineData(FocusInput.RightTrigger)]
    [InlineData(FocusInput.PageUp)]
    [InlineData(FocusInput.PageDown)]
    public void PagingKeysDoNotRequestFocusOrScroll(FocusInput input)
    {
        Assert.Equal(FocusRouteKind.Stop, Key(Home(Rail("row")), "row", 2, input).Kind);
        Assert.Equal(FocusRouteKind.Stop, Key(FocusMap.Detail(new("hero", 2), []), FocusMap.Actions, 1, input).Kind);
    }
}
