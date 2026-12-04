using System.Globalization;
using System.Text;

namespace Bale.Core.Layout;

/// <summary>The resting first screens the layout check knows (ui-spec Part B.1).</summary>
public enum LayoutCheckPage
{
    Home,
    Library,
    /// <summary>The For You landing, which shares the Home and library layout.</summary>
    ForYou,
    DetailMovie,
    DetailSeries,
    Grid,
}

/// <summary>The card geometry of the first row, as <see cref="LayoutTokens"/> names it.</summary>
public enum LayoutCardShape
{
    Poster,
    Wide,
    Cast,
}

/// <summary>What a measured element is, which decides the rules it is checked against.</summary>
public enum LayoutPart
{
    /// <summary>The info box's logo slot (the title slot, whether a logo or the text title fills it).</summary>
    LogoSlot,
    Metadata,
    Synopsis,
    /// <summary>The info box's details line.</summary>
    Details,
    /// <summary>Detail's action row (the row of buttons, not one button).</summary>
    ActionRow,
    /// <summary>The first row's top element: its heading, the first season tab, or a first section without a heading.</summary>
    FirstRow,
    /// <summary>A first-row card's slot (its item template root), listed left to right.</summary>
    Card,
    /// <summary>The artwork box of the first-row card with the same name.</summary>
    CardArt,
    /// <summary>An action-row button; its icon and labels carry the same name.</summary>
    Button,
    ButtonIcon,
    /// <summary>A button label; <see cref="LayoutElement.Baseline"/> is its first line's baseline.</summary>
    ButtonLabel,
    /// <summary>Any other visible text, checked only against the content edges.</summary>
    Text,
    /// <summary>A visible focus ring, which must end inside the safe area.</summary>
    FocusRing,
    /// <summary>The section after the first row, which must start at or below the canvas bottom.</summary>
    FollowingSection,
}

/// <summary>An element's bounds in canvas units (epx on Xbox).</summary>
public readonly record struct LayoutBox(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public double CentreX => X + Width / 2;
    public double CentreY => Y + Height / 2;
}

/// <summary>
/// A row or section the console found, for <see cref="LayoutCheck.PickRows"/>: <paramref name="Top"/> is its heading's top
/// (or its own), <paramref name="Visible"/> whether any of it shows inside its scroll viewport, <paramref name="HasFocus"/>
/// whether it holds focus.
/// </summary>
public readonly record struct LayoutRowCandidate(string Name, double Top, bool Visible, bool HasFocus);

/// <summary>Indexes into the candidates; -1 when there is none.</summary>
public readonly record struct LayoutRowPick(int First, int Following);

/// <summary>One measured element. <paramref name="Baseline"/> is a label's first baseline in canvas units, when known.</summary>
public readonly record struct LayoutElement(LayoutPart Part, string Name, LayoutBox Bounds, double? Baseline = null);

public enum LayoutComparison
{
    Equal,
    AtLeast,
    AtMost,
}

/// <summary>One expected-vs-actual check. A null <see cref="Actual"/> means the element was not found.</summary>
public sealed record LayoutCheckRow(
    string Element, string Measure, LayoutComparison Comparison, double Expected, double? Actual, double Tolerance)
{
    public bool Pass => Actual is { } actual && Comparison switch
    {
        LayoutComparison.Equal => Math.Abs(actual - Expected) <= Tolerance + Epsilon,
        LayoutComparison.AtLeast => actual >= Expected - Tolerance - Epsilon,
        _ => actual <= Expected + Tolerance + Epsilon,
    };

    // Transforms on the console return doubles such as 314.49999999999994 for 314.5.
    private const double Epsilon = 1e-6;
}

public sealed record LayoutCheckResult(
    LayoutCheckPage Page, double Tolerance, IReadOnlyList<LayoutCheckRow> Rows, IReadOnlyList<string> Notes)
{
    public int Failures => Rows.Count(row => !row.Pass);
    public bool Pass => Failures == 0;

    /// <summary>Plain text for the debug server: one line per check, then the notes and a final result line.</summary>
    public string Format()
    {
        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture,
            $"layout-check: {LayoutCheck.PageName(Page)}, tolerance {Number(Tolerance)} epx, centre lines {Number(LayoutCheck.CentreTolerance)} epx\n");
        foreach (var row in Rows)
        {
            var status = row.Actual is null ? "MISS" : row.Pass ? "PASS" : "FAIL";
            var actual = row.Actual is { } value ? Number(value) : "-";
            var op = row.Comparison switch
            {
                LayoutComparison.AtLeast => ">=",
                LayoutComparison.AtMost => "<=",
                _ => row.Pass ? "=" : "!=",
            };
            var delta = row.Actual is { } measured && !row.Pass && row.Comparison == LayoutComparison.Equal
                ? $" ({(measured - row.Expected >= 0 ? "+" : string.Empty)}{Number(measured - row.Expected)})"
                : string.Empty;
            text.Append(CultureInfo.InvariantCulture,
                $"{status}  {row.Element,-30} {row.Measure,-16} {actual,8} {op,-2} {Number(row.Expected)}{delta}\n");
        }

        foreach (var note in Notes) text.Append("note: ").Append(note).Append('\n');
        if (Pass) text.Append(CultureInfo.InvariantCulture, $"result: PASS ({Rows.Count} checks)\n");
        else text.Append(CultureInfo.InvariantCulture, $"result: FAIL ({Failures} of {Rows.Count} checks failed)\n");
        return text.ToString();
    }

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
}

/// <summary>
/// Compares a page's measured element bounds with the positions <see cref="LayoutTokens"/> computes (ui-spec Part B.1),
/// for the debug server's layout check. Pure: the console collects the bounds, this decides pass or fail.
/// </summary>
public static class LayoutCheck
{
    public const double DefaultTolerance = 0.5;
    /// <summary>Icons and labels sit on their button's centre line within this, whatever the position tolerance.</summary>
    public const double CentreTolerance = 1;
    public const double MaximumTolerance = 4;

    public static string PageName(LayoutCheckPage page) => page switch
    {
        LayoutCheckPage.Home => "home",
        LayoutCheckPage.Library => "library",
        LayoutCheckPage.ForYou => "foryou",
        LayoutCheckPage.DetailMovie => "detail-movie",
        LayoutCheckPage.Grid => "grid",
        _ => "detail-series",
    };

    public static bool TryParsePage(string? name, out LayoutCheckPage page)
    {
        foreach (var candidate in Enum.GetValues<LayoutCheckPage>())
        {
            if (string.Equals(PageName(candidate), name, StringComparison.Ordinal))
            {
                page = candidate;
                return true;
            }
        }

        page = default;
        return false;
    }

    /// <summary>
    /// Picks the first row from what the console found: the visible row that holds focus, else the visible row whose top
    /// is nearest the first-row line, never the first in tree order (rows scrolled above the viewport stay in the tree).
    /// The following section is the nearest one below it by position, visible or not (it starts at the canvas bottom).
    /// </summary>
    public static LayoutRowPick PickRows(LayoutTokens tokens, IReadOnlyList<LayoutRowCandidate> rows)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(rows);
        var first = -1;
        for (var i = 0; i < rows.Count && first < 0; i++)
        {
            if (rows[i].Visible && rows[i].HasFocus) first = i;
        }

        if (first < 0)
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i].Visible && (first < 0 || Distance(rows[i]) < Distance(rows[first]))) first = i;
            }
        }

        return new(first, first < 0 ? -1 : FollowingRow(rows, rows[first].Top));

        double Distance(LayoutRowCandidate row) => Math.Abs(row.Top - tokens.FirstRowLine);
    }

    /// <summary>The candidate nearest below <paramref name="firstTop"/>, or -1.</summary>
    public static int FollowingRow(IReadOnlyList<LayoutRowCandidate> rows, double firstTop)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var following = -1;
        for (var i = 0; i < rows.Count; i++)
        {
            if (rows[i].Top > firstTop + RowOrderEpsilon && (following < 0 || rows[i].Top < rows[following].Top))
                following = i;
        }

        return following;
    }

    private const double RowOrderEpsilon = 1e-6;

    /// <summary>
    /// Checks <paramref name="elements"/> against <paramref name="tokens"/>. <paramref name="firstRowShape"/> is the
    /// first row's card geometry, or null when the first row has no cards (a Detail page whose first section is its
    /// details); cards are then not required.
    /// </summary>
    public static LayoutCheckResult Run(LayoutTokens tokens, LayoutCheckPage page, LayoutCardShape? firstRowShape,
        IReadOnlyList<LayoutElement> elements, double tolerance = DefaultTolerance)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(elements);
        if (!double.IsFinite(tolerance) || tolerance < 0 || tolerance > MaximumTolerance)
            throw new ArgumentOutOfRangeException(nameof(tolerance), tolerance, $"Tolerance must be 0 to {MaximumTolerance}.");

        var check = new Checker(tokens, tolerance);
        var detail = page is LayoutCheckPage.DetailMovie or LayoutCheckPage.DetailSeries;
        var series = page == LayoutCheckPage.DetailSeries;
        var visible = elements.Where(check.OnCanvas).ToList();

        CheckInfoBox(check, visible, detail);
        CheckFirstRow(check, visible, series, firstRowShape, out var slots);
        if (detail) CheckButtons(check, visible);
        CheckEdges(check, visible, slots);
        CheckFocusRings(check, visible);
        CheckFollowingSection(check, visible);
        return new LayoutCheckResult(page, tolerance, check.Rows, check.Notes);
    }

    /// <summary>Checks B.2 title and art boxes in the two resting rows, or the empty message.</summary>
    public static LayoutCheckResult RunGrid(LayoutTokens tokens, bool checkTitle, LayoutBox? title,
        double? scrollError, IReadOnlyList<LayoutBox?> art, LayoutBox? empty, double tolerance = DefaultTolerance)
    {
        var check = new Checker(tokens, tolerance);
        void Equal(string element, string measure, double expected, double? actual)
        {
            if (actual is { } value) check.Equal(element, measure, expected, value);
            else check.Missing(element, measure, expected);
        }

        if (checkTitle)
        {
            Equal("grid title", "top", tokens.GridTitleLine.Top, title?.Y);
            Equal("grid title", "bottom", tokens.GridTitleLine.Bottom, title?.Bottom);
        }
        if (scrollError is { } error) Equal("grid offset", "pitch error", 0, error);
        for (var i = 0; i < art.Count; i++)
        {
            var row = i / tokens.Poster.Count;
            var column = i % tokens.Poster.Count;
            var name = $"row {row + 1}, column {column + 1}";
            Equal(name, "art top", tokens.GridFirstArtTop + row * tokens.GridRowPitch, art[i]?.Y);
            Equal(name, "art left", tokens.Poster.LeftPositions[column], art[i]?.X);
            Equal(name, "art width", tokens.Poster.Width, art[i]?.Width);
            Equal(name, "art height", tokens.Poster.Height, art[i]?.Height);
        }
        if (empty is { } message)
        {
            Equal("empty message", "centre x", tokens.EmptyCentreX, message.CentreX);
            Equal("empty message", "centre y", tokens.EmptyCentreY, message.CentreY);
        }

        return new LayoutCheckResult(LayoutCheckPage.Grid, tolerance, check.Rows, check.Notes);
    }

    private static void CheckInfoBox(Checker check, List<LayoutElement> elements, bool detail)
    {
        var tokens = check.Tokens;
        var info = tokens.InfoBox;
        Band(LayoutPart.LogoSlot, "logo slot", info.Logo, required: true);
        Band(LayoutPart.Metadata, "metadata", info.Metadata, required: true);
        Band(LayoutPart.Synopsis, "synopsis", info.Synopsis, required: false, width: info.SynopsisWidth);
        Band(LayoutPart.Details, "details line", info.Details, required: false);
        if (detail) Band(LayoutPart.ActionRow, "action row", info.Buttons, required: true);

        void Band(LayoutPart part, string name, LayoutBand band, bool required, double? width = null)
        {
            var element = elements.FirstOrDefault(candidate => candidate.Part == part);
            if (element.Name is null)
            {
                if (required) check.Missing(name, "top", band.Top);
                else check.Notes.Add($"{name} not shown; its band is not checked");
                return;
            }

            check.Equal(name, "left", tokens.ContentLeft, element.Bounds.X);
            check.Equal(name, "top", band.Top, element.Bounds.Y);
            check.Equal(name, "height", band.Height, element.Bounds.Height);
            if (width is { } expectedWidth) check.Equal(name, "width", expectedWidth, element.Bounds.Width);
        }
    }

    private static void CheckFirstRow(Checker check, List<LayoutElement> elements, bool series, LayoutCardShape? shape,
        out CardSlots? slots)
    {
        var tokens = check.Tokens;
        slots = null;
        var firstRow = elements.FirstOrDefault(element => element.Part == LayoutPart.FirstRow);
        var rowName = series ? "season tabs" : "first row";
        if (firstRow.Name is null)
        {
            check.Missing(rowName, "top", tokens.FirstRowLine);
        }
        else
        {
            check.Equal(rowName, "left", tokens.ContentLeft, firstRow.Bounds.X);
            check.Equal(rowName, "top", tokens.FirstRowLine, firstRow.Bounds.Y);
            if (series) check.Equal(rowName, "height", tokens.TabHeight, firstRow.Bounds.Height);
            else if (shape is not null) check.Equal(rowName, "heading height", tokens.Heading.LineHeight, firstRow.Bounds.Height);
        }

        if (shape is not { } cardShape)
        {
            check.Notes.Add("first row has no cards; card slots are not checked");
            return;
        }

        var geometry = cardShape switch
        {
            LayoutCardShape.Poster => tokens.Poster,
            LayoutCardShape.Wide => tokens.Wide,
            _ => tokens.Cast,
        };
        slots = geometry;
        var lead = series ? tokens.TabHeight : tokens.Heading.LineHeight;
        var artTop = tokens.FirstRowLine + lead + tokens.GapMedium;
        var cards = elements.Where(element => element.Part == LayoutPart.Card).ToList();
        var arts = elements.Where(element => element.Part == LayoutPart.CardArt).ToList();
        if (cards.Count == 0)
        {
            check.Missing("card 1", "left", geometry.LeftPositions[0]);
            return;
        }

        for (var i = 0; i < cards.Count; i++)
        {
            var name = i < geometry.Count ? $"card {i + 1}" : $"card {i + 1} (next)";
            var left = geometry.LeftPositions[0] + i * geometry.Pitch;
            check.Equal(name, "slot left", left, cards[i].Bounds.X);
            check.Equal(name, "slot width", geometry.Width, cards[i].Bounds.Width);
            var match = arts.FirstOrDefault(art => art.Name == cards[i].Name);
            if (match.Name is null)
            {
                check.Missing(name, "art top", artTop);
                continue;
            }

            var art = match.Bounds;
            check.Equal(name, "art left", left + geometry.ArtworkLeftOffset, art.X);
            check.Equal(name, "art top", artTop, art.Y);
            check.Equal(name, "art width", geometry.ArtworkWidth, art.Width);
            check.Equal(name, "art height", geometry.Height, art.Height);
        }

        if (cards.Count < geometry.Count)
            check.Notes.Add($"first row shows {cards.Count} of {geometry.Count} {cardShape.ToString().ToLowerInvariant()} slots");
    }

    private static void CheckButtons(Checker check, List<LayoutElement> elements)
    {
        var tokens = check.Tokens;
        var buttons = elements.Where(element => element.Part == LayoutPart.Button).ToList();
        if (buttons.Count == 0)
        {
            check.Missing("button", "top", tokens.InfoBox.Buttons.Top);
            return;
        }

        foreach (var button in buttons)
        {
            var name = $"button {button.Name}";
            var centre = button.Bounds.CentreY;
            check.Equal(name, "top", tokens.InfoBox.Buttons.Top, button.Bounds.Y);
            check.Equal(name, "height", tokens.ButtonHeight, button.Bounds.Height);
            foreach (var icon in elements.Where(element => element.Part == LayoutPart.ButtonIcon && element.Name == button.Name))
                check.Equal(name, "icon centre", centre, icon.Bounds.CentreY, CentreTolerance);
            foreach (var label in elements.Where(element => element.Part == LayoutPart.ButtonLabel && element.Name == button.Name))
                check.Equal(name, "label centre", centre, OpticalCentre(tokens, label), CentreTolerance);
        }
    }

    /// <summary>
    /// A label's optical centre lies halfway between the middles of its capitals and its lowercase (ui-spec §B.1); without
    /// a measured baseline, the baseline is one Inter ascender at body size below the label's top.
    /// </summary>
    private static double OpticalCentre(LayoutTokens tokens, LayoutElement label)
    {
        var baseline = label.Baseline
            ?? label.Bounds.Y + (double)LayoutTokens.InterAscentUnits / LayoutTokens.InterUnitsPerEm * tokens.Body.Size;
        return baseline - tokens.LabelOpticalCentreAboveBaseline;
    }

    /// <summary>
    /// No visible text or card crosses the content edges. The faded cards are the spec's exception: the next card on the
    /// right (a card past the row's slot count, and any text that starts inside its slot) and, on a scrolled row, the
    /// previous card on the left (text that ends before the first slot). Focus rings are checked separately.
    /// </summary>
    private static void CheckEdges(Checker check, List<LayoutElement> elements, CardSlots? slots)
    {
        var tokens = check.Tokens;
        var cardIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var card in elements.Where(element => element.Part == LayoutPart.Card))
            cardIndex.TryAdd(card.Name, cardIndex.Count);
        var checkedCount = 0;
        var exempt = 0;
        foreach (var element in elements)
        {
            if (element.Part is not (LayoutPart.Text or LayoutPart.Card or LayoutPart.CardArt)) continue;
            var index = element.Part == LayoutPart.Text ? -1 : cardIndex.GetValueOrDefault(element.Name, -1);
            if (slots is { } row && (index >= row.Count || InFadedSlot(check, row, element)))
            {
                exempt++;
                continue;
            }

            checkedCount++;
            var name = element.Part switch
            {
                LayoutPart.Text => $"text \"{Shorten(element.Name)}\"",
                LayoutPart.Card => $"card {index + 1}",
                _ => $"card {index + 1} art",
            };
            check.AtLeastQuietly(name, "left edge", tokens.ContentLeft, element.Bounds.X);
            check.AtMostQuietly(name, "right edge", tokens.ContentRight, element.Bounds.Right);
        }

        check.Notes.Add($"content edges {Number(tokens.ContentLeft)}-{Number(tokens.ContentRight)}: {checkedCount} texts and cards checked"
            + (exempt > 0 ? $", {exempt} in the faded edge cards skipped" : string.Empty));
    }

    /// <summary>Left edge of the card after the row's last full slot, the one the right margin fades.</summary>
    private static double NextCardLeft(CardSlots row) => row.LeftPositions[0] + row.Count * row.Pitch;

    private static bool InFadedSlot(Checker check, CardSlots row, LayoutElement element) =>
        element.Bounds.Bottom > check.Tokens.FirstRowLine
        && (element.Bounds.X >= NextCardLeft(row) - check.Tolerance
            || element.Bounds.Right <= row.LeftPositions[0] + check.Tolerance);

    private static void CheckFocusRings(Checker check, List<LayoutElement> elements)
    {
        var tokens = check.Tokens;
        var rings = elements.Where(element => element.Part == LayoutPart.FocusRing).ToList();
        if (rings.Count == 0) check.Notes.Add("no focus ring on screen");
        foreach (var ring in rings)
        {
            var name = $"focus ring {Shorten(ring.Name)}";
            check.AtLeast(name, "left", tokens.SafeLeft, ring.Bounds.X);
            check.AtMost(name, "right", tokens.SafeRight, ring.Bounds.Right);
            check.AtLeast(name, "top", tokens.SafeTop, ring.Bounds.Y);
            check.AtMost(name, "bottom", tokens.SafeBottom, ring.Bounds.Bottom);
        }
    }

    private static void CheckFollowingSection(Checker check, List<LayoutElement> elements)
    {
        var tokens = check.Tokens;
        var sections = elements.Where(element => element.Part == LayoutPart.FollowingSection).ToList();
        if (sections.Count == 0) check.Notes.Add("no following section");
        foreach (var section in sections)
            check.AtLeast($"next section {Shorten(section.Name)}", "top", tokens.Platform.Height, section.Bounds.Y);
    }

    private static string Shorten(string text) => text.Length <= 18 ? text : text[..15] + "...";

    private static string Number(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private sealed class Checker(LayoutTokens tokens, double tolerance)
    {
        public LayoutTokens Tokens { get; } = tokens;
        public double Tolerance { get; } = tolerance;
        public List<LayoutCheckRow> Rows { get; } = [];
        public List<string> Notes { get; } = [];

        // Elements wholly above the safe top (rows scrolled away) or from the canvas bottom down are not on screen. The
        // following section starts at the canvas bottom by design, so it is always kept and checked by its top.
        public bool OnCanvas(LayoutElement element)
        {
            var box = element.Bounds;
            if (!(box.Width >= 0 && box.Height >= 0 && double.IsFinite(box.X) && double.IsFinite(box.Y))) return false;
            if (element.Part == LayoutPart.FollowingSection) return true;
            return box.Right > 0 && box.X < Tokens.Platform.Width && box.Bottom > Tokens.SafeTop && box.Y < Tokens.Platform.Height;
        }

        public void Equal(string element, string measure, double expected, double actual, double? within = null) =>
            Rows.Add(new(element, measure, LayoutComparison.Equal, expected, actual, within ?? Tolerance));

        public void AtLeast(string element, string measure, double limit, double actual) =>
            Rows.Add(new(element, measure, LayoutComparison.AtLeast, limit, actual, Tolerance));

        public void AtMost(string element, string measure, double limit, double actual) =>
            Rows.Add(new(element, measure, LayoutComparison.AtMost, limit, actual, Tolerance));

        // Edge rules cover every text on screen, so only a crossing is listed; the note counts the rest.
        public void AtLeastQuietly(string element, string measure, double limit, double actual)
        {
            var row = new LayoutCheckRow(element, measure, LayoutComparison.AtLeast, limit, actual, Tolerance);
            if (!row.Pass) Rows.Add(row);
        }

        public void AtMostQuietly(string element, string measure, double limit, double actual)
        {
            var row = new LayoutCheckRow(element, measure, LayoutComparison.AtMost, limit, actual, Tolerance);
            if (!row.Pass) Rows.Add(row);
        }

        public void Missing(string element, string measure, double expected) =>
            Rows.Add(new(element, measure, LayoutComparison.Equal, expected, null, Tolerance));
    }
}
