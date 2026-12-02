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

    [Theory]
    [InlineData(false, false, 0, 493.46)]
    [InlineData(false, false, 1, 493.46)]
    [InlineData(false, false, 3, 493.46)]
    [InlineData(true, false, 0, 502.46)]
    [InlineData(true, false, 1, 502.46)]
    [InlineData(true, false, 3, 502.46)]
    [InlineData(true, true, 3, 512.46)]
    public void CompactFirstScreenFitsEveryRow(bool series, bool textFloor, int synopsisLines, double expectedBottom)
    {
        var y = DetailFirstScreenLayout.HeroTop;

        void Row(double height, double gap = 0)
        {
            y += gap;
            Assert.InRange(y, DetailFocusScroll.TitleSafeInset, SafeLine);
            y += height;
            Assert.InRange(y, DetailFocusScroll.TitleSafeInset, SafeLine);
        }

        var titleLine = Resolve(StyleSetter("SkylineDetailTitleStyle", "LineHeight"));
        var subtitleLine = Resolve(StyleSetter("SkylineDetailSubtitleStyle", "LineHeight"));
        Assert.True(DetailFirstScreenLayout.LogoHeight >= Math.Max(2 * titleLine, titleLine + 2 + 2 * subtitleLine));
        Row(DetailFirstScreenLayout.LogoHeight);
        Row(Height(Named("Metadata")), DetailFirstScreenLayout.EditorialGap);
        var synopsis = Named("Synopsis");
        Assert.Equal(3, Number(synopsis, "MaxLines"));
        if (synopsisLines > 0) Row(synopsisLines * Number(synopsis, "LineHeight"), DetailFirstScreenLayout.EditorialGap);
        Row(DetailFirstScreenLayout.CreditHeight, DetailFirstScreenLayout.CreditGap);

        var titleBlockBottom = DetailFirstScreenLayout.HeroTop + DetailFirstScreenLayout.TitleBlockHeight;
        Assert.True(y <= titleBlockBottom);
        y = titleBlockBottom;
        Assert.Equal(DetailFirstScreenLayout.VideoDetailsHeight, Height(Named("PlaybackSummary")));
        Row(DetailFirstScreenLayout.VideoDetailsHeight, DetailFirstScreenLayout.StripGap);
        Row(Height(Named("Actions")), series ? DetailFirstScreenLayout.SeriesActionsGap : 19);
        Row(RowHeight(Named("ActionStatus")));

        var layout = series ? RailSlotLayout.HomeLandscape : RailSlotLayout.HomePoster;
        var visual = series ? RailFocusVisual.Episode : RailFocusVisual.Card;
        var artHeight = series ? layout.CardHeight : layout.CardWidth;
        if (series)
        {
            var chip = Named("Seasons").Descendants(Ui + "ToggleButton").Single();
            var tabMargin = Thickness(Resource("SkylineDetailSeasonInset"));
            Row(Height(chip), DetailFirstScreenLayout.EpisodesTopGap + tabMargin.Top);
            y += tabMargin.Bottom;
        }
        else
        {
            Row(Metric("SkylineSectionHeaderLineHeight"), Thickness(Resource("SkylineDetailLeafBodyInset")).Top);
            y += Metric("SkylineDetailHeaderGap");
        }

        var inset = DetailFirstScreenLayout.RailVerticalInset;
        var (padding, margin) = CardRailMetrics.Layout(layout.CardWidth, artHeight,
            new RailInsets(layout.SideInset, inset, layout.TrailingInset, inset), visual);
        var focusRoom = CardRailMetrics.Headroom(artHeight, visual);
        Row(artHeight, padding.Top + margin.Top);
        Assert.InRange(y - artHeight - focusRoom, DetailFocusScroll.TitleSafeInset, SafeLine);
        Assert.InRange(y + focusRoom, DetailFocusScroll.TitleSafeInset, SafeLine);

        if (series)
        {
            var captionGap = Metric("SkylineDetailEpisodeCaptionGap");
            Row(textFloor ? 18 : Metric("SkylineDetailEpisodeTitleLineHeight"), captionGap);
            Row(textFloor ? 15 : Metric("SkylineDetailEpisodeMetadataLineHeight"), Metric("SkylineDetailEpisodeCaptionLineGap"));
            Assert.True(y + CardRailMetrics.CaptionFocusDrop(artHeight, CardRailMetrics.ArtScale, captionGap) <= SafeLine);
        }
        else
        {
            var caption = Page.Descendants(Ui + "DataTemplate")
                .Single(element => (string?)element.Attribute(Xaml + "Key") == "CastTemplate");
            var lines = caption.Descendants(Ui + "TextBlock").ToArray();
            Row(Resolve(StyleSetter("SkylineDetailCastNameStyle", "LineHeight")), Thickness(Attribute(lines[0], "Margin")).Top);
            Row(Resolve(StyleSetter("SkylineDetailCastRoleStyle", "Height")), Thickness(Attribute(lines[1], "Margin")).Top);
        }

        Row(padding.Bottom + margin.Bottom);
        Assert.Equal(expectedBottom, y, precision: 2);
    }

    [Fact]
    public void CompactHeroUsesOneShiftFromTheLandingMarquee()
    {
        Assert.Equal(30, DetailFirstScreenLayout.HeroTop);
        Assert.Equal(95, DetailFirstScreenLayout.LandingTitleTop);
        Assert.Equal(DetailFirstScreenLayout.HeroTop, DetailFirstScreenLayout.LandingTitleTop - DetailFirstScreenLayout.DetailHeroShift);
        Assert.True(DetailFirstScreenLayout.DetailHeroShift >= Metric("SkylineBarTop") + Metric("SkylineBarHeight"));

        var landingStripTop = DetailFirstScreenLayout.LandingTitleTop + DetailFirstScreenLayout.TitleBlockHeight
            + DetailFirstScreenLayout.StripGap;
        var detailStripTop = DetailFirstScreenLayout.HeroTop + DetailFirstScreenLayout.TitleBlockHeight
            + DetailFirstScreenLayout.StripGap;
        Assert.Equal(DetailFirstScreenLayout.DetailHeroShift, landingStripTop - detailStripTop);
        Assert.Equal(4, DetailFirstScreenLayout.LandingRowsTop - (landingStripTop + DetailFirstScreenLayout.VideoDetailsHeight));
    }

    /// <summary>Content-space bottoms of the episode card's caption and of the rail's resting padding below it.</summary>
    private static (double Caption, double Rail) EpisodeBottoms(double heroTop)
    {
        var editorial = Named("CreditLine").Parent!;
        var y = heroTop + editorial.Elements().Sum(RowHeight)
            + RowHeight(Named("PlaybackSummary")) + Thickness(Attribute(Named("VideoDetails"), "Margin")).Top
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
