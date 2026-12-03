namespace Bale.Core.Browse;

public enum FocusZoneLayout { Horizontal, Vertical, Grid }
public enum FocusEntryRule { Remembered, Selected, First, Named }
public enum FocusEdgeKind { Stop, NextZone, Named }
public enum FocusBackDestination { Pop, Home, Exit }

public readonly record struct FocusEdge(FocusEdgeKind Kind, string? ZoneId = null)
{
    public static FocusEdge NextZone => new(FocusEdgeKind.NextZone);
    public static FocusEdge Named(string zoneId) => new(FocusEdgeKind.Named, zoneId);
}

public readonly record struct FocusAddress(string ZoneId, int Item);

/// <summary>Focusable items in their logical order. Indices refer to this snapshot of the zone.</summary>
public sealed record FocusZone(string Id, int Count, FocusEntryRule EntryRule = FocusEntryRule.First,
    FocusZoneLayout Layout = FocusZoneLayout.Horizontal, int Columns = 1)
{
    public int? Remembered { get; init; }
    public int? Selected { get; init; }
    public int? NamedItem { get; init; }

    public FocusEdge Left { get; init; }
    public FocusEdge Right { get; init; }
    public FocusEdge Up { get; init; }
    public FocusEdge Down { get; init; }

    internal FocusZone WithVerticalNeighbors() => this with { Up = FocusEdge.NextZone, Down = FocusEdge.NextZone };
}

/// <param name="CapturesDirections">A dwell preview is open for Back, but directions still belong to its anchor tab until it is entered.</param>
public sealed record FocusOverlay(FocusZone Zone, bool CapturesDirections = true)
{
    public FocusAddress? ReturnTo { get; init; }
}

/// <summary>Ordered zones for one page. The view supplies current selection, memory and the topmost overlay.</summary>
public sealed record FocusMap(IReadOnlyList<FocusZone> Zones, FocusBackDestination Back)
{
    public const string TopBar = "top-bar";
    public const string Synopsis = "synopsis";
    public const string Actions = "actions";
    public const string Seasons = "seasons";
    public const string Episodes = "episodes";

    public string? DefaultContentZone { get; init; }
    public FocusAddress? RememberedContent { get; init; }
    public FocusOverlay? Overlay { get; init; }
    public int? MenuAnchorItem { get; init; }

    /// <summary>
    /// A landing's info box is not focusable (ui-spec B.1, §6.3): a synopsis zone never joins the landing's order, so
    /// Up from the first row reaches the top bar. Only Detail's synopsis is a zone.
    /// </summary>
    public static FocusMap Landing(FocusZone topBar, IEnumerable<FocusZone> rows, bool home) =>
        new([topBar with { Id = TopBar, EntryRule = FocusEntryRule.Selected, Down = FocusEdge.NextZone },
            .. rows.Where(zone => zone.Id != Synopsis).Select(zone => zone.WithVerticalNeighbors())],
            home ? FocusBackDestination.Exit : FocusBackDestination.Home);

    public static FocusMap Detail(FocusZone actions, IEnumerable<FocusZone> sections,
        FocusZone? seasons = null, FocusZone? episodes = null, bool hasSynopsis = false)
    {
        var zones = new List<FocusZone>();
        if (hasSynopsis) zones.Add(new(Synopsis, 1) { Down = FocusEdge.NextZone });
        zones.Add((actions with { Id = Actions, EntryRule = FocusEntryRule.Remembered }).WithVerticalNeighbors()
            with { Up = hasSynopsis ? FocusEdge.NextZone : default });
        if (seasons is not null)
            zones.Add((seasons with { Id = Seasons, EntryRule = FocusEntryRule.Selected }).WithVerticalNeighbors());
        if (episodes is not null)
            zones.Add((episodes with { Id = Episodes, EntryRule = FocusEntryRule.Remembered }).WithVerticalNeighbors());
        zones.AddRange(sections.Select(zone => zone.WithVerticalNeighbors()));
        return new(zones, FocusBackDestination.Pop) { DefaultContentZone = Actions };
    }
}
