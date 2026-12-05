namespace Bale.Core.Layout;

public readonly record struct AzColumnRow(double Top, LayoutText Text);

/// <summary>The gapless, vertically centred magnified column from UI spec B.2.3.</summary>
public static class AzColumnLayout
{
    public const int EntryCount = 28;

    public static AzColumnRow[] Rows(LayoutTokens tokens, int highlight)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(highlight);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(highlight, EntryCount);
        var rows = new AzColumnRow[EntryCount];
        double height = 0;
        for (int index = 0; index < rows.Length; index++)
        {
            var text = Math.Abs(index - highlight) switch
            {
                0 => tokens.AzHighlightText,
                1 => tokens.AzAdjacentText,
                2 => tokens.AzNearText,
                _ => tokens.AzRestText,
            };
            rows[index] = new(height, text);
            height += text.LineHeight;
        }

        var band = tokens.AzColumnBand;
        // Preserve the exact centre as in the reference render, even at the ends where fewer rows magnify.
        double top = band.Top + (band.Height - height) / 2;
        for (int index = 0; index < rows.Length; index++)
            rows[index] = rows[index] with { Top = rows[index].Top + top };
        return rows;
    }
}
