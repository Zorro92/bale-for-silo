namespace Bale.Core.Layout;

/// <summary>
/// Menu position and row capacity in canvas coordinates (UI spec §B.3). Rows are 24u in two lines when they have details and
/// 20u in one line otherwise (<see cref="LayoutTokens.MenuRowHeightFor"/>), so a list mixes heights. A list too tall for its
/// space is capped: it shows whole rows plus, at each end that can still scroll, a hint that is half of the row it cuts.
/// </summary>
public readonly record struct OverlayMenuLayout(
    double Left, double Top, double Width, double Height, double RowsHeight, int WholeRows, bool IsCapped)
{
    public double Bottom => Top + Height;

    /// <summary>The height of each row: two lines when it has details, else one (<paramref name="hasDetails"/> per row).</summary>
    public static double[] RowHeights(LayoutTokens tokens, IEnumerable<bool> hasDetails)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        return hasDetails.Select(tokens.MenuRowHeightFor).ToArray();
    }

    public static OverlayMenuLayout ForDetail(LayoutTokens tokens, double openerBottom, IReadOnlyList<double> rowHeights,
        bool hasHeader, double dividerHeight = 0)
    {
        var bottom = Math.Clamp(tokens.Snap(openerBottom), tokens.SafeTop, tokens.SafeBottom);
        var size = Fit(tokens, bottom - tokens.SafeTop, rowHeights, hasHeader, dividerHeight);
        return size with { Left = tokens.MenuPanelLeft, Top = bottom - size.Height };
    }

    public static OverlayMenuLayout ForCalendarFilter(LayoutTokens tokens, double openerBottom,
        IReadOnlyList<double> rowHeights)
    {
        var top = tokens.Snap(openerBottom + tokens.GapSmall);
        var size = Fit(tokens, tokens.SafeBottom - top, rowHeights, hasHeader: false, dividerHeight: 0);
        return size with { Left = tokens.MenuPanelLeft, Top = top };
    }

    public static OverlayMenuLayout ForCard(LayoutTokens tokens, double cardLeft, double cardTop, double cardWidth,
        IReadOnlyList<double> rowHeights)
    {
        var available = tokens.SafeBottom - tokens.SafeTop;
        var size = Fit(tokens, available, rowHeights, hasHeader: false, dividerHeight: 0);
        if (size.IsCapped) size = Fit(tokens, available, rowHeights, hasHeader: true, dividerHeight: 0);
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

    private static OverlayMenuLayout Fit(LayoutTokens tokens, double available, IReadOnlyList<double> rows, bool hasHeader,
        double dividerHeight)
    {
        var chrome = (hasHeader ? tokens.MenuHeaderHeight : 0) + 2 * tokens.MenuPanelPadding;
        var fullHeight = rows.Sum() + dividerHeight;
        var rowSpace = Math.Max(0, available - chrome);
        if (fullHeight <= rowSpace)
            return new(0, 0, tokens.MenuPanelWidth, chrome + fullHeight, fullHeight, rows.Count, false);

        // The separator only splits uncapped action groups. The opening window, whole rows from the top plus the hint of the
        // row they cut, sets the list's height; later windows take as many whole rows as fit in it (Viewport).
        var whole = 0;
        var used = 0.0;
        while (whole + 1 < rows.Count && used + rows[whole] + tokens.MenuHint(rows[whole + 1]) <= rowSpace)
            used += rows[whole++];
        var height = Math.Min(rowSpace, used + tokens.MenuHint(rows[whole]));
        return new(0, 0, tokens.MenuPanelWidth, Math.Min(available, chrome + height), height, whole, true);
    }

    /// <summary>
    /// The rows that show while <paramref name="focusedRow"/> has focus, moving row by row from the window that started at
    /// <paramref name="previousFirst"/>: whole rows between hints that are half of each row cut. A window shorter than
    /// <see cref="RowsHeight"/> (rows of mixed heights) is centred in it.
    /// </summary>
    public OverlayMenuViewport Viewport(LayoutTokens tokens, IReadOnlyList<double> rowHeights, int previousFirst, int focusedRow)
    {
        if (!IsCapped || rowHeights.Count == 0) return new(0, 0, RowsHeight, 0, 0);

        var count = rowHeights.Count;
        var frame = RowsHeight;
        double Above(int first) => first > 0 ? tokens.MenuHint(rowHeights[first - 1]) : 0;
        double Below(int last) => last < count - 1 ? tokens.MenuHint(rowHeights[last + 1]) : 0;
        double Rows(int first, int last)
        {
            var sum = 0.0;
            for (var i = first; i <= last; i++) sum += rowHeights[i];
            return sum;
        }
        double Extent(int first, int last) => Above(first) + Rows(first, last) + Below(last);
        // A window grows by whole rows; its extent only grows with them, so each scan stops at the first row that no longer fits.
        int LastFrom(int first)
        {
            var last = first;
            while (last + 1 < count && Extent(first, last + 1) <= frame) last++;
            return last;
        }
        int FirstTo(int last)
        {
            var first = last;
            while (first > 0 && Extent(first - 1, last) <= frame) first--;
            return first;
        }

        var lastFirst = FirstTo(count - 1);
        var focused = Math.Clamp(focusedRow, 0, count - 1);
        var start = Math.Clamp(previousFirst, 0, lastFirst);
        if (focused < start) start = focused;
        else if (focused > LastFrom(start)) start = FirstTo(focused);
        start = Math.Clamp(start, 0, lastFirst);
        var end = LastFrom(start);
        var above = Above(start);
        return new(start, Rows(0, start - 1) - above, Extent(start, end), above, Below(end));
    }
}

/// <summary>A capped list's window: its first whole row, scroll offset, height and the hint heights at each end (0 = none).</summary>
public readonly record struct OverlayMenuViewport(int FirstRow, double Offset, double Height, double HintAbove, double HintBelow)
{
    public bool ShowAbove => HintAbove > 0;
    public bool ShowBelow => HintBelow > 0;
}
