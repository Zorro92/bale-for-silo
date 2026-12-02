using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Bale.Core.Browse;
using Bale.Core.Detail;
using Bale.Xbox.Services;

namespace Bale.Core.Tests;

/// <summary>
/// The series Detail page's pinned first screen against Xbox's bottom title-safe line (docs/design-review.md item 4).
/// Arithmetic over the XAML's fixed sizes, not a UWP render check: the console screenshot confirms it.
/// </summary>
public class DetailSeriesLayoutTests
{
    private static readonly XNamespace Ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XDocument Page = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "DetailPage.xaml"));
    private static readonly XDocument Title = XboxXaml("Controls", "TitleBlock.xaml");
    private static readonly XDocument Strip = XboxXaml("Controls", "VideoDetailsStrip.xaml");
    private static readonly XDocument Theme = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Skyline.xaml"));

    /// <summary>513 epx: Microsoft's 5% title-safe inset above the bottom of Bale's 540 epx layout.</summary>
    private const double SafeLine = 540 - DetailFocusScroll.TitleSafeInset;

    /// <summary>InterVariable.ttf's line spacing ((1984 + 494) / 2048 em): the line an unsized TextBlock holds, even empty.</summary>
    private const double InterLine = 2478d / 2048;

    [Fact]
    public void TheSeriesHeroLiftEndsTheEpisodeRailAtTheBottomSafeLine()
    {
        var hero = Thickness(Resource("SkylineDetailHeroInset"));
        var series = Thickness(Resource("SkylineDetailSeriesHeroInset"));
        Assert.Equal((48d, 58d, 48d, 0d), hero); // TvDetailHero.kt HERO_TOP_INSET.
        Assert.Equal((hero.Left, hero.Right, hero.Bottom), (series.Left, series.Right, series.Bottom));

        // The 0.2.838 title-safe pass: unlifted, the focused card's title and air date sit in the bottom 27 epx.
        Assert.True(EpisodeBottoms(hero.Top).Caption > SafeLine);

        // TVDetailLayout.heroTopInset lands the first rail, its vertical padding included, just above the safe area.
        var (caption, rail) = EpisodeBottoms(series.Top);
        Assert.True(rail <= SafeLine);
        Assert.True(caption <= SafeLine - 6);
        // The smallest whole lift that does it, and the hero stays inside the top title-safe line.
        Assert.True(EpisodeBottoms(series.Top + 1).Rail > SafeLine);
        Assert.True(series.Top >= DetailFocusScroll.TitleSafeInset);
    }

    [Fact]
    public void OnlyASeriesPageLiftsItsHero()
    {
        Assert.Equal("{StaticResource SkylineDetailHeroInset}", Attribute(Named("Hero"), "Margin"));
        Assert.Equal("{StaticResource SkylineDetailHeroInset}", StateSetter("LeafBody", "Hero.Margin"));
        Assert.Equal("{StaticResource SkylineDetailSeriesHeroInset}", StateSetter("SeriesBody", "Hero.Margin"));
        // Android passes compactSeries = isSeriesDetail; Bale's body state follows the same title type.
        Assert.Contains("UsesSeriesLayout(ItemDetail detail) => CompactLayout ? detail.PlaysEpisodes : detail.IsSeries;", Source("DetailPage.xaml.cs"));
    }

    [Fact]
    public void CastHasBothDetailSideInsetsWhileEpisodesBleedAtTheEnd()
    {
        Assert.Equal((48d, 6d, 48d, 6d), Thickness(StyleSetter("SkylineDetailCastRailStyle", "services:RailLayout.ContentInset")));
        Assert.Equal((48d, 6d, 0d, 6d), Thickness(StyleSetter("SkylineDetailEpisodeRailStyle", "services:RailLayout.ContentInset")));
    }

    [Fact]
    public void ThePrimaryViewportStaysPinnedWhileSupportingSectionsCentre()
    {
        // TVSeriesDetailView enterPrimary and TvItemDetailScreen.kt's fixed first viewport: the hero, season tabs and
        // episodes never move the page; supporting sections centre within the safe lines.
        var code = Source("DetailPage.xaml.cs");
        Assert.Contains("_seasonsRail.Entered += () => ScrollTo(0);", code);
        Assert.Contains("_episodesRail.Entered += () => ScrollTo(0);", code);
        Assert.Contains("ScrollTo(DetailFocusScroll.Target(", code);
        Assert.Contains("DetailFocusScroll.Target(top, RecommendationsSection.ActualHeight", Source("RequestDetailPage.xaml.cs"));
    }

    public static TheoryData<bool, int, bool, string, bool> CompactFirstRows()
    {
        var cases = new TheoryData<bool, int, bool, string, bool>();
        foreach (var logo in new[] { true, false })
        foreach (var lines in new[] { 0, 1, 3 })
        foreach (var textFloor in new[] { false, true })
        {
            foreach (var row in new[] { "cast", "trailers", "posters" })
            {
                cases.Add(logo, lines, false, row, textFloor);
                cases.Add(logo, lines, true, row, textFloor);
            }
            cases.Add(logo, lines, true, "episodes", textFloor);
        }

        return cases;
    }

    [Theory]
    [MemberData(nameof(CompactFirstRows))]
    public void CompactFirstScreenFitsEveryRow(bool logo, int synopsisLines, bool series, string rail, bool textFloor)
    {
        var preview = CompactPreview(textFloor);
        var screen = preview.Screen;
        var row = rail switch
        {
            "cast" => preview.Cast,
            "trailers" => preview.Trailers,
            "posters" => preview.Posters,
            _ => preview.Episodes,
        };
        var placement = screen.PlaceFirstRow(row, series);
        var title = logo ? screen.TitleHeight : 2 * screen.Type.TitleLine;
        Assert.Equal(screen.TitleHeight, title);
        var subtitleTitle = screen.Type.TitleLine + Number(Named("TextTitle"), "Spacing")
            + Resolve(StyleSetter("SkylineDetailSubtitleStyle", "LineHeight"));
        Assert.True(subtitleTitle <= title);

        var synopsis = synopsisLines == 0 ? 0 : screen.Unit + synopsisLines * screen.Type.SynopsisLine;
        var contentBottom = screen.HeroTop + title + screen.Unit + screen.Type.Metadata + synopsis + screen.Unit + screen.Type.Credit;
        Assert.True(contentBottom <= screen.StripTop - screen.Unit);
        Assert.Equal(191, screen.StripTop);
        Assert.Equal(215, screen.ActionsTop);
        Assert.Equal(253, screen.ActionsBottom);
        Assert.Equal(289, screen.SeasonBandTop + screen.SeasonBandHeight);
        Assert.Equal(Height(Named("Actions")), screen.Type.Actions);
        Assert.Equal(Height(Named("PlaybackSummary")), screen.Type.VideoDetails);
        Assert.Equal(Height(Named("Seasons").Descendants(Ui + "ToggleButton").Single()), screen.Type.SeasonTab);

        Assert.Equal(screen.HeroTop - DetailFocusScroll.TitleSafeInset, SafeLine - placement.Bottom);
        Assert.Equal((series ? screen.SeasonBandTop + screen.SeasonBandHeight : screen.ActionsBottom) + placement.Gap, placement.Top);
        Assert.True(placement.Gap >= screen.Unit);
        var visual = rail switch
        {
            "trailers" => RailFocusVisual.Trailer,
            "episodes" => RailFocusVisual.Episode,
            _ => RailFocusVisual.Card,
        };
        var artRoom = CardRailMetrics.Headroom(row.Art, visual);
        Assert.InRange(placement.ArtTop - artRoom, screen.HeroTop, screen.FirstRowBottom);
        Assert.InRange(placement.ArtTop + row.Art + artRoom, screen.HeroTop, placement.CaptionBottom);
        Assert.Equal(placement.Bottom, placement.CaptionBottom + row.FocusReserve + screen.RailInset);
        var captionFocusDrop = CardRailMetrics.CaptionFocusDrop(row.Art,
            visual == RailFocusVisual.Trailer ? CardRailMetrics.TrailerScale : CardRailMetrics.ArtScale, row.CaptionGap);
        Assert.True(placement.CaptionBottom + captionFocusDrop + screen.RailInset <= placement.Bottom);

        var expectedArtTop = rail switch
        {
            "cast" => 374,
            "trailers" => textFloor ? 348.5 : 358.5,
            "posters" => textFloor ? 327.5 : 333,
            _ => textFloor ? 349 : 359,
        };
        Assert.Equal(expectedArtTop, placement.ArtTop);
    }

    [Fact]
    public void CompactPreviewRejectsARowWithoutEvenOneUnitOfClearance()
    {
        var compact = CompactPreview(textFloor: true);
        var row = compact.Posters with { Art = compact.Posters.Art + 5 };
        Assert.Throws<ArgumentOutOfRangeException>(() => compact.Screen.PlaceFirstRow(row, series: true));
    }

    [Fact]
    public void CompactHeroUsesOneShiftFromTheLandingBar()
    {
        var screen = CompactPreview().Screen;
        Assert.Equal(31, screen.HeroTop);
        Assert.Equal(93, screen.LandingTitleTop);
        Assert.Equal(screen.HeroTop, screen.LandingTitleTop - screen.HeroShift);
        Assert.Equal(Metric("SkylineBarTop") + Metric("SkylineBarHeight") + screen.Unit, screen.HeroShift);
        Assert.Equal(screen.Unit, screen.LandingRowsTop - (screen.StripTop + screen.HeroShift + screen.Type.VideoDetails));
        Assert.Equal(277, screen.LandingRowsTop);
    }

    private static DetailPreviewLayout CompactPreview(bool textFloor = false) => new(key => textFloor ? key switch
    {
        "SkylineCaptionTitleLineHeight" or "SkylineDetailEpisodeTitleLineHeight" => 18,
        "SkylineCaptionSubtitleLineHeight" => 15.5,
        "SkylineDetailEpisodeMetadataLineHeight" or "SkylineDetailTrailerTitleSize" => 15,
        "SkylineDetailTrailerSecondarySize" => 12,
        _ => Metric(key),
    } : Metric(key));

    /// <summary>Content-space bottoms of the episode card's caption and of the rail's resting padding below it.</summary>
    private static (double Caption, double Rail) EpisodeBottoms(double heroTop)
    {
        var editorial = Named("CreditLine").Parent!;
        var y = heroTop + editorial.Elements().Sum(RowHeight)
            + RowHeight(Named("PlaybackSummary")) + Thickness(Attribute(Named("PlaybackBlock"), "Margin")).Top
            + Height(Named("Actions")) + Thickness(Attribute(Named("ActionsRow"), "Margin")).Top
            + RowHeight(Named("ActionStatus"));

        y += Thickness(Attribute(Named("EpisodesSection"), "Margin")).Top;
        // Season tabs: one chip inside the items panel's margin (TvSeasonPicker.kt).
        var seasons = Named("Seasons");
        var tabs = Thickness(Attribute(seasons.Descendants(Ui + "StackPanel").Single(), "Margin"));
        y += tabs.Top + Height(seasons.Descendants(Ui + "ToggleButton").Single()) + tabs.Bottom;

        // The episode rail: RailLayout's resting padding, the still and both caption lines (TvDetailEpisodeRail.kt).
        var inset = Thickness(StyleSetter("SkylineDetailEpisodeRailStyle", "services:RailLayout.ContentInset"));
        var (padding, _) = CardRailMetrics.Layout(Metric("SkylineDetailEpisodeWidth"), Metric("SkylineDetailEpisodeHeight"),
            new RailInsets(inset.Left, inset.Top, inset.Right, inset.Bottom), RailFocusVisual.Episode);
        var caption = y + padding.Top + Metric("SkylineDetailEpisodeHeight") + Metric("SkylineDetailEpisodeCaptionGap")
            + Metric("SkylineDetailEpisodeTitleLineHeight") + Metric("SkylineDetailEpisodeCaptionLineGap")
            + Metric("SkylineDetailEpisodeMetadataLineHeight");
        return (caption, caption + padding.Bottom);
    }

    private static double RowHeight(XElement row)
    {
        var margin = row.Attribute("Margin") is { } value ? Thickness((string)value) : default;
        return margin.Top + margin.Bottom + Height(row);
    }

    private static double Height(XElement element)
    {
        if (element.Attribute("Height") is { } height) return Resolve((string)height);
        if (element.Attribute("Style") is { } style && StyleSetterOrNull(Key((string)style), "Height") is { } styled)
            return Resolve(styled);
        // The hero's action row: its tallest button.
        if (element.Name == Ui + "ItemsControl") return element.Elements(Ui + "Button").Max(Height);
        // ActionStatus: one line of Inter at its size, held while the status is empty too.
        if (element.Name == Ui + "TextBlock") return Number(element, "FontSize") * InterLine;
        throw new InvalidOperationException($"No height for {element.Name.LocalName}");
    }

    private static XDocument XboxXaml(params string[] path) =>
        XDocument.Load(Path.Combine([AppContext.BaseDirectory, "xbox-xaml", .. path]));

    private static XElement Named(string name) =>
        Page.Descendants().Concat(Title.Descendants()).Concat(Strip.Descendants())
            .Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    private static string StateSetter(string state, string target) => Attribute(Page.Descendants(Ui + "VisualState")
        .Single(element => (string?)element.Attribute(Xaml + "Name") == state)
        .Descendants(Ui + "Setter").Single(setter => (string?)setter.Attribute("Target") == target), "Value");

    private static string Source(string file) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", file));

    private static XElement Resource(string key) =>
        Theme.Root!.Elements().Single(element => (string?)element.Attribute(Xaml + "Key") == key);

    private static string StyleSetter(string key, string property) => StyleSetterOrNull(key, property)
        ?? throw new InvalidOperationException($"{key} sets no {property}");

    private static string? StyleSetterOrNull(string key, string property)
    {
        var style = Resource(key);
        var setter = style.Elements(Ui + "Setter").SingleOrDefault(element => (string?)element.Attribute("Property") == property);
        if (setter is not null) return Attribute(setter, "Value");
        return style.Attribute("BasedOn") is { } basedOn ? StyleSetterOrNull(Key((string)basedOn), property) : null;
    }

    private static string Key(string reference) => Regex.Match(reference, @"^\{StaticResource (\w+)\}$").Groups[1].Value;

    private static double Resolve(string value) =>
        value.StartsWith('{') ? Metric(Key(value)) : double.Parse(value, CultureInfo.InvariantCulture);

    private static double Metric(string key) => double.Parse(Resource(key).Value, CultureInfo.InvariantCulture);

    private static double Number(XElement element, string name) =>
        element.Attribute(name) is { } value ? Resolve((string)value) : 0;

    private static string Attribute(XElement element, string name) => (string?)element.Attribute(name)
        ?? throw new InvalidOperationException($"{element.Name.LocalName} has no {name}");

    private static (double Left, double Top, double Right, double Bottom) Thickness(string value)
    {
        if (value.StartsWith('{')) value = Resource(Key(value)).Value;
        var parts = value.Split(',').Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        return (parts[0], parts[1], parts[2], parts[3]);
    }

    private static (double Left, double Top, double Right, double Bottom) Thickness(XElement resource) =>
        Thickness(resource.Value);
}
