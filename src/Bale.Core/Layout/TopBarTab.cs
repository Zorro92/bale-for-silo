using Bale.Core.Browse;

namespace Bale.Core.Layout;

/// <summary>Top-bar destinations in visual and directional order (B.7, TB-8).</summary>
public enum TopBarTab
{
    Search,
    Home,
    Movies,
    Series,
    Music,
    Audiobooks,
    Mixed,
    ForYou,
    Calendar,
}

public readonly record struct TopBarTabState(bool Current, bool Expanded, double PillOpacity, double IconOpacity)
{
    public static TopBarTabState Resolve(TopBarTab tab, TopBarTab? current, TopBarTab? focused, bool barFocused)
    {
        bool selected = tab == current;
        double fill = (selected, barFocused) switch
        {
            (true, true) => LayoutColors.TopBarCurrentPillFocusedOpacity,
            (true, false) => LayoutColors.TopBarCurrentPillRestOpacity,
            (false, true) => LayoutColors.TopBarPillFocusedOpacity,
            _ => LayoutColors.TopBarPillRestOpacity,
        };
        double icon = selected || barFocused
            ? LayoutColors.TopBarOtherLabelFocusedOpacity
            : LayoutColors.TopBarOtherLabelRestOpacity;
        return new(selected, tab == focused, fill, icon);
    }
}

public readonly record struct TopBarMark(double X, double Y, double Width, double Height);

public static class TopBarLayout
{
    public const int GlyphGrid = 24;
    public const int GlyphStroke = 2;
    public const int FocusMilliseconds = 120; // TM-1

    public static TopBarTab Destination(string? page, LibraryTabType? library) => (page, library) switch
    {
        ("search", _) => TopBarTab.Search,
        ("foryou", _) => TopBarTab.ForYou,
        ("calendar", _) => TopBarTab.Calendar,
        (_, LibraryTabType.Movies) => TopBarTab.Movies,
        (_, LibraryTabType.Series) => TopBarTab.Series,
        (_, LibraryTabType.Music) => TopBarTab.Music,
        (_, LibraryTabType.Audiobooks) => TopBarTab.Audiobooks,
        (_, null) => TopBarTab.Home,
        _ => TopBarTab.Mixed,
    };

    public static double IconInset(LayoutTokens tokens) => (tokens.TopBarHeight - tokens.TopBarIconSize) / 2;
    public static double LabelLeft(LayoutTokens tokens) => IconInset(tokens) + tokens.TopBarIconSize + tokens.TopBarLabelGap;

    public static double Width(LayoutTokens tokens, bool expanded, double labelWidth) => expanded
        ? LabelLeft(tokens) + labelWidth + tokens.TopBarLabelEndPadding
        : tokens.TopBarHeight;

    // B.4 uses the same ink bounds for all the Lucide tabs. Center the mark in the
    // remaining space below the nominal icon ink or the centered Inter label's baseline.
    public static TopBarMark Mark(LayoutTokens tokens, bool expanded, double labelWidth)
    {
        double iconUnit = tokens.TopBarIconSize / GlyphGrid;
        double height = tokens.TopBarMarkHeight;
        double inkBottom = expanded
            ? (tokens.TopBarHeight + tokens.Body.Size * (LayoutTokens.InterAscentUnits - LayoutTokens.InterDescentUnits)
                / LayoutTokens.InterUnitsPerEm) / 2
            : IconInset(tokens) + 22 * iconUnit;
        return new(expanded ? LabelLeft(tokens) : IconInset(tokens) + 4 * iconUnit,
            (inkBottom + tokens.TopBarHeight - height) / 2, expanded ? labelWidth : 16 * iconUnit, height);
    }
}
