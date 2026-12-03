namespace Bale.Core.Layout;

/// <summary>Menu position and row capacity in canvas coordinates (UI spec §B.3).</summary>
public readonly record struct OverlayMenuLayout(
    double Left, double Top, double Width, double Height, double RowsHeight, int WholeRows, bool IsCapped)
{
    public double Bottom => Top + Height;

    public static OverlayMenuLayout ForDetail(LayoutTokens tokens, double openerBottom, int rowCount, bool hasHeader,
        double dividerHeight = 0)
    {
        var bottom = Math.Clamp(tokens.Snap(openerBottom), tokens.SafeTop, tokens.SafeBottom);
        var size = Fit(tokens, bottom - tokens.SafeTop, rowCount, hasHeader, dividerHeight);
        return size with { Left = tokens.MenuPanelLeft, Top = bottom - size.Height };
    }

    public static OverlayMenuLayout ForCard(LayoutTokens tokens, double cardLeft, double cardTop, double cardWidth,
        int rowCount)
    {
        var available = tokens.SafeBottom - tokens.SafeTop;
        var size = Fit(tokens, available, rowCount, hasHeader: false, dividerHeight: 0);
        if (size.IsCapped) size = Fit(tokens, available, rowCount, hasHeader: true, dividerHeight: 0);
        var rightOfCard = tokens.Snap(cardLeft + cardWidth + tokens.GapMedium);
        var leftOfCard = tokens.Snap(cardLeft - tokens.GapMedium - size.Width);
        var lastLeft = tokens.ContentRight - size.Width;
        var left = rightOfCard <= lastLeft ? rightOfCard : leftOfCard;
        return size with
        {
            Left = Math.Clamp(left, tokens.ContentLeft, lastLeft),
            Top = Math.Clamp(tokens.Snap(cardTop), tokens.SafeTop, tokens.SafeBottom - size.Height),
        };
    }

    private static OverlayMenuLayout Fit(LayoutTokens tokens, double available, int rows, bool hasHeader, double dividerHeight)
    {
        var chrome = (hasHeader ? tokens.MenuHeaderHeight : 0) + 2 * tokens.MenuPanelPadding;
        var fullHeight = rows * tokens.MenuRowHeight + dividerHeight;
        var rowSpace = Math.Max(0, available - chrome);
        if (fullHeight <= rowSpace)
            return new(0, 0, tokens.MenuPanelWidth, chrome + fullHeight, fullHeight, rows, false);

        // The separator is used for uncapped action groups. In a scrolling list every row has the same pitch.
        var whole = Math.Min(rows, Math.Max(0, (int)Math.Floor((rowSpace - tokens.MenuHalfRow) / tokens.MenuRowHeight)));
        var height = Math.Min(rowSpace, whole * tokens.MenuRowHeight + tokens.MenuHalfRow);
        return new(0, 0, tokens.MenuPanelWidth, Math.Min(available, chrome + height), height, whole, true);
    }

    public OverlayMenuViewport Viewport(LayoutTokens tokens, int rowCount, int previousFirst, int focusedRow)
    {
        if (!IsCapped) return new(0, 0, RowsHeight, false, false);

        var capacity = Math.Max(1, WholeRows);
        var lastFirst = Math.Max(0, rowCount - capacity);
        var first = Math.Clamp(previousFirst, 0, lastFirst);
        var middleCapacity = Math.Max(1, capacity - 1);
        var last = first + (first == 0 || first == lastFirst ? capacity : middleCapacity) - 1;
        if (focusedRow < first) first = focusedRow;
        if (focusedRow > last)
            first = focusedRow - middleCapacity + 1;
        first = Math.Clamp(first, 0, lastFirst);

        var showAbove = first > 0;
        var showBelow = first + capacity < rowCount;
        // In the middle, fit both hints by giving one full row's space to the two halves.
        var both = showAbove && showBelow && capacity > 1;
        var extent = both ? (capacity - 1) * tokens.MenuRowHeight + 2 * tokens.MenuHalfRow : RowsHeight;
        var topHint = showAbove && (both || !showBelow);
        var offset = first * tokens.MenuRowHeight - (topHint ? tokens.MenuHalfRow : 0);
        return new(first, offset, extent, topHint, showBelow);
    }
}

public readonly record struct OverlayMenuViewport(int FirstRow, double Offset, double Height, bool ShowAbove, bool ShowBelow);
