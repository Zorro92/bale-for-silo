using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Bale.Core.Browse;
using Bale.Core.Connection;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;

namespace Bale.Core.Tests;

/// <summary>
/// Stage 4's shared MediaGrid (docs/ui-structure-audit.md): one grid definition (Themes/MediaCards.xaml), one layout
/// (MediaGridLayout over CatalogGridLayout) and one helper (Services/MediaGrid) behind every media grid page. Declarative
/// guards over the XAML and code plus the real layout math; nothing here renders UWP.
/// </summary>
public sealed class MediaGridTests
{
    private static readonly XNamespace Ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly string XamlRoot = Path.Combine(AppContext.BaseDirectory, "xbox-xaml");
    private static readonly string SrcRoot = Path.Combine(AppContext.BaseDirectory, "xbox-src");
    private static readonly XDocument Skyline = XDocument.Load(Path.Combine(XamlRoot, "Themes", "Skyline.xaml"));
    private static readonly XDocument Cards = XDocument.Load(Path.Combine(XamlRoot, "Themes", "MediaCards.xaml"));

    // Each page's grid and its padding token, with the preset it attaches.
    public static TheoryData<string, string, string, string> GridPages => new()
    {
        { "CatalogGridPage", "Cards", "SkylineCatalogPagePadding", "Posters" },
        { "PersonPage", "Works", "SkylinePersonPagePadding", "Posters" },
        { "SearchPage", "Results", "SkylineSearchResultsPadding", "Search" },
    };

    [Theory]
    // Library Browse, Person, Library Collections, pushed catalogs: six 127 epx columns at the 48 epx sides.
    [InlineData("SkylineLibraryBrowseGridPadding", "Posters", 6, 147, 127)]
    [InlineData("SkylinePersonPagePadding", "Posters", 6, 147, 127)]
    [InlineData("SkylineLibraryCollectionsInset", "Posters", 6, 147, 127)]
    [InlineData("SkylineCatalogPagePadding", "Catalog", 6, 147, 127)]
    [InlineData("SkylinePersonalGridPadding", "Catalog", 6, 147, 127)]
    // D6: eight dense 88 epx Home cards, centred in 90 epx columns.
    [InlineData("SkylinePersonalInlineGridPadding", "SavedList", 8, 110, 88)]
    [InlineData("SkylinePersonalGridPadding", "SavedList", 8, 110, 88)]
    // D5: tvOS's 110 epx Search posters, six fit inside the 48 epx sides.
    [InlineData("SkylineSearchResultsPadding", "Search", 6, 147, 110)]
    public void EveryGridFitsItsColumnsInsideTheTitleSafeSides(string paddingKey, string preset, int columns, double slot, double card)
    {
        var padding = Thickness(paddingKey);
        var layout = MediaGridLayout.Measure(960 - padding.Left - padding.Right, Spec(preset));

        Assert.Equal(48, padding.Left);
        // The last container's 20 epx gap is part of the viewport: the grid ends at the 48 epx line.
        Assert.Equal(48, padding.Right + MediaGridLayout.ColumnGap);
        Assert.Equal(columns, layout.Columns);
        Assert.Equal(slot, layout.ItemWidth);
        Assert.Equal(card, layout.CardWidth);
        Assert.True(padding.Left + columns * layout.ItemWidth - MediaGridLayout.ColumnGap <= 960 - 48);
    }

    [Theory]
    [InlineData(0, 6)]
    [InlineData(34, 6)]
    [InlineData(112, 6)]
    public void LibraryBrowseKeepsSixColumnsBesideTheAlphabetRail(double railMargin, int columns)
    {
        // TvAlphabetRail.kt / TVLibraryGridView.swift:98-108: the rail narrows the same six-column grid.
        var layout = MediaGridLayout.Measure(960 - railMargin - 48 - 28, MediaGridSpec.Posters);
        Assert.Equal(columns, layout.Columns);
        Assert.Equal(layout.ItemWidth - MediaGridLayout.ColumnGap, layout.CardWidth);
        Assert.True(layout.ItemWidth * columns <= 960 - railMargin - 48 - 28);
    }

    [Fact]
    public void PresetsCopyTvosColumnsCardsAndCaptionFamilies()
    {
        // TVCatalogGrid.swift:24,115 / TVMediaCard.swift:67,271: six columns of centred-caption posters.
        Assert.Equal(new MediaGridSpec(6, MediaCardKind.GridPoster), MediaGridSpec.Posters);
        // CatalogGrid.swift:35-44,255-277: MediaCard, captions left.
        Assert.Equal(new MediaGridSpec(6, MediaCardKind.GridHomePoster), MediaGridSpec.Catalog);
        // WatchlistView.swift:38-43,249-252 / SiloTheme.swift:356: eight columns of 176 pt dense cards.
        Assert.Equal(new MediaGridSpec(8, MediaCardKind.GridHomePoster, 88), MediaGridSpec.SavedList);
        // SearchView.swift:289-290 / TVCatalogGrid.swift:50-61: 220 pt cards, as many columns as fit, at most six.
        Assert.Equal(new MediaGridSpec(6, MediaCardKind.GridPoster, 110, FitColumns: true), MediaGridSpec.Search);
        // TVCatalogGrid.swift:41-42: 40 / 60 pt gaps everywhere.
        Assert.Equal(20, MediaGridLayout.ColumnGap);
        Assert.Equal(30, MediaGridLayout.RowGap);
        Assert.Equal(MediaGridLayout.ColumnGap, Double("SkylineCardGap"));
    }

    [Theory]
    [InlineData(127, 190.5)]
    [InlineData(127, 127)]
    [InlineData(88, 132)]
    [InlineData(110, 165)]
    [InlineData(130, 195)]
    public void EveryGridCardCarriesTheSameHeadroomAndAThirtyEpxRowGap(double width, double height)
    {
        var margin = MediaGridLayout.CardMargin(width, height, width);

        // On the 960x540 canvas every grid card's focus envelope fits the shared 13 epx, so headers can subtract it.
        Assert.Equal(CardRailMetrics.GridTopInset, margin.Top);
        Assert.Equal(13, margin.Top);
        Assert.True(margin.Top >= CardRailMetrics.Headroom(height));
        // Caption bottom to the next row's art: TVCatalogGrid.swift:42's 60 pt.
        Assert.Equal(MediaGridLayout.RowGap, margin.Bottom + margin.Top);
        Assert.Equal(0, margin.Left);
        Assert.Equal(0, margin.Right);
    }

    [Fact]
    public void FixedCardsAreCentredInTheirColumn()
    {
        var saved = MediaGridLayout.Measure(884, MediaGridSpec.SavedList);
        var margin = MediaGridLayout.CardMargin(saved.CardWidth, 132, saved.ColumnWidth);
        Assert.Equal(90, saved.ColumnWidth);
        Assert.Equal(1, margin.Left);
        Assert.Equal(1, margin.Right);
        Assert.Equal(saved.ColumnWidth, margin.Left + saved.CardWidth + margin.Right);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    [InlineData(60)]
    public void UnmeasuredGridsKeepAColumnAndAPositiveCard(double available)
    {
        foreach (var spec in new[] { MediaGridSpec.Posters, MediaGridSpec.Catalog, MediaGridSpec.SavedList, MediaGridSpec.Search })
        {
            var layout = MediaGridLayout.Measure(available, spec);
            Assert.InRange(layout.Columns, 1, spec.Columns);
            Assert.True(layout.CardWidth >= 1);
        }
    }

    [Fact]
    public void CardsTakeTheirFamilysCaptionAndTheGridMargins()
    {
        var card = new MediaCard("c", "movie", "Title", null, null, null, null, null, null, null, null, null, null, [], null, null, null);

        var poster = new CardView(card, "", 110, 165, MediaCardKind.GridPoster, 127);
        Assert.Equal(8, poster.CaptionSpacing);
        Assert.Equal(TextAlignment.Center, poster.CaptionAlignment);
        Assert.Equal(new Thickness(8.5, 13, 8.5, 17), poster.CardMargin);
        Assert.Equal(127, poster.ColumnWidth);

        // MediaCard.swift:566,663,700: Home cards keep their 11 epx gap and left captions in a grid.
        var home = new CardView(card, "", 88, 132, MediaCardKind.GridHomePoster, 90);
        Assert.Equal(11, home.CaptionSpacing);
        Assert.Equal(TextAlignment.Left, home.CaptionAlignment);
        Assert.Equal(new Thickness(1, 13, 1, 17), home.CardMargin);

        // A personal-state write keeps the card's column.
        home.UpdateCard(card with { Title = "Renamed" });
        Assert.Equal(new Thickness(1, 13, 1, 17), home.CardMargin);
        Assert.Equal(90, home.ColumnWidth);

        // Rails get their envelope from RailLayout, never the grid margins.
        foreach (var kind in new[] { MediaCardKind.HomePoster, MediaCardKind.HomeLandscape, MediaCardKind.DetailPoster })
        {
            var rail = new CardView(card, "", 110, 165, kind, 127);
            Assert.Equal(new Thickness(0), rail.CardMargin);
            Assert.Equal(0, rail.ColumnWidth);
        }
    }

    [Fact]
    public void LibraryBrowsePlaceholdersFillTwoRowsOfTheMeasuredGrid()
    {
        // TVLibraryGridView.swift:193-207 / PosterSkeletons.swift:5-12: twelve 2:3 placeholders at six columns.
        var slot = MediaGridLayout.Measure(884, MediaGridSpec.Posters);
        var skeleton = MediaGridSkeletonView.Rows(slot);

        Assert.Equal(12, skeleton.Count);
        Assert.All(skeleton, view =>
        {
            Assert.Equal(127, view.Width);
            Assert.Equal(190.5, view.Height);
            // The ItemsControl has no container margin: the placeholder carries the column gap itself.
            Assert.Equal(new Thickness(0, 13, MediaGridLayout.ColumnGap, 17), view.Margin);
            Assert.Equal(slot.ItemWidth, view.Margin.Left + view.Width + view.Margin.Right);
        });
        var style = Resource(Skyline, "SkylineMediaGridSkeletonStyle");
        Assert.Equal("#17FFFFFF", Setter(style, "Background")); // white 9%
        Assert.Equal("{StaticResource SkylineCardRadius}", Setter(style, "CornerRadius"));
    }

    [Fact]
    public void TheSharedGridStyleCarriesTheCardTemplateGapsAndWrapPanel()
    {
        var grid = Resource(Cards, "SkylineMediaGridStyle");
        Assert.Equal("GridView", (string?)grid.Attribute("TargetType"));
        Assert.Equal("{StaticResource SkylineMediaCardTemplate}", Setter(grid, "ItemTemplate"));
        Assert.Equal("views:CardView", (string?)Resource(Cards, "SkylineMediaCardTemplate").Attribute(Xaml + "DataType"));
        Assert.Equal("{StaticResource SkylineMediaGridItemStyle}", Setter(grid, "ItemContainerStyle"));
        Assert.Equal("False", Setter(grid, "IsTabStop"));
        Assert.Equal("None", Setter(grid, "SelectionMode"));
        Assert.Equal("True", Setter(grid, "IsItemClickEnabled"));
        Assert.Equal("Disabled", Setter(grid, "ScrollViewer.HorizontalScrollMode"));
        var panel = grid.Elements(Ui + "Setter").Single(setter => (string?)setter.Attribute("Property") == "ItemsPanel")
            .Descendants(Ui + "ItemsWrapGrid").Single();
        Assert.Equal("Horizontal", (string?)panel.Attribute("Orientation"));
        // MediaGrid sets the column count from the page's preset.
        Assert.Null(panel.Attribute("MaximumRowsOrColumns"));

        var item = Resource(Cards, "SkylineMediaGridItemStyle");
        Assert.Equal("{StaticResource SkylineGridItemStyle}", (string?)item.Attribute("BasedOn"));
        Assert.Equal("{StaticResource SkylineMediaGridItemMargin}", Setter(item, "Margin"));
        Assert.Equal((0d, 0d, MediaGridLayout.ColumnGap, 0d), Thickness("SkylineMediaGridItemMargin"));
        // TVCatalogGrid.swift:110: rows align their cards at the top.
        Assert.Equal("Top", Setter(item, "VerticalContentAlignment"));

        var row = Resource(Cards, "SkylineMediaGridRowStyle");
        Assert.Equal("{StaticResource SkylineMediaGridStyle}", (string?)row.Attribute("BasedOn"));
        Assert.Equal("Disabled", Setter(row, "ScrollViewer.VerticalScrollMode"));
        Assert.Equal("0", Setter(row, "Padding"));

        Assert.Equal("views:MediaGridSkeletonView",
            (string?)Resource(Cards, "SkylineMediaGridSkeletonTemplate").Attribute(Xaml + "DataType"));
    }

    [Theory]
    [MemberData(nameof(GridPages))]
    public void EachGridPageUsesTheSharedGridAndOnlySetsItsPadding(string page, string grid, string padding, string preset)
    {
        var xaml = XDocument.Load(Path.Combine(XamlRoot, page + ".xaml"));
        var element = Named(xaml, grid);
        Assert.Equal("GridView", element.Name.LocalName);
        Assert.Equal("{StaticResource SkylineMediaGridStyle}", (string?)element.Attribute("Style"));
        Assert.Equal($"{{StaticResource {padding}}}", (string?)element.Attribute("Padding"));
        foreach (var local in new[] { "ItemTemplate", "ItemContainerStyle", "ItemsPanel", "SelectionMode", "GotFocus", "LostFocus", "PreviewKeyDown" })
        {
            Assert.Null(element.Attribute(local));
            Assert.Null(element.Element(Ui + $"GridView.{local}"));
        }

        // Visual states may move the grid's padding, never its container style.
        Assert.DoesNotContain(xaml.Descendants(Ui + "Setter"), setter =>
            (string?)setter.Attribute("Target") is { } target && target.StartsWith(grid + ".Item", StringComparison.Ordinal));

        var code = string.Concat(Directory.GetFiles(SrcRoot, page + "*.cs").Select(File.ReadAllText));
        Assert.Contains("private readonly ObservableCollection<CardView> _cards = [];", code);
        Assert.Contains($"MediaGrid.Attach({grid}, _cards, MediaGridSpec.{preset});", code);
        Assert.DoesNotMatch($@"\b{grid}\.(ItemsSource|ItemTemplate|ItemContainerStyle|ItemsPanel)\s*=", code);
        Assert.DoesNotContain("new CardView(", code);
    }

    [Fact]
    public void CatalogSourcesPickTheirTvosGrid()
    {
        var code = File.ReadAllText(Path.Combine(SrcRoot, "CatalogGridPage.xaml.cs"));
        var spec = Regex.Match(code, @"private MediaGridSpec GridSpec => _entry\.Source switch\s*\{(?<arms>.*?)\};", RegexOptions.Singleline)
            .Groups["arms"].Value;
        Assert.Matches(@"LibraryCatalogSource \{ IsPersonal: true \} => MediaGridSpec\.SavedList", spec);
        Assert.Matches(@"HistoryCatalogSource or SectionBrowseSource or LibraryCatalogSource \{ IsCollection: true \} => MediaGridSpec\.Catalog", spec);
        Assert.Matches(@"_ => MediaGridSpec\.Posters", spec);
        Assert.Contains("_grid.Spec = GridSpec;", code);
    }

    [Fact]
    public void LibraryCollectionsRowsAreSharedGridRowsUnderMonoEyebrows()
    {
        var xaml = XDocument.Load(Path.Combine(XamlRoot, "LibraryCollectionsPage.xaml"));
        var rows = xaml.Descendants(Ui + "DataTemplate").Single(template => (string?)template.Attribute(Xaml + "Key") == "CollectionCardsTemplate");
        var grid = rows.Elements(Ui + "GridView").Single();
        Assert.Equal("{StaticResource SkylineMediaGridRowStyle}", (string?)grid.Attribute("Style"));
        Assert.Null(grid.Attribute("ItemTemplate"));
        Assert.Null(grid.Attribute("ItemContainerStyle"));
        Assert.Null(grid.Element(Ui + "GridView.ItemsPanel"));
        var header = xaml.Descendants(Ui + "DataTemplate").Single(template => (string?)template.Attribute(Xaml + "Key") == "CollectionHeaderTemplate")
            .Elements(Ui + "TextBlock").Single();
        Assert.Equal("{x:Bind Eyebrow}", (string?)header.Attribute("Text"));
        Assert.Null(header.Element(Ui + "TextBlock.RenderTransform"));

        // D9, TVLibraryCollectionsView.swift:81-91: uppercase monospaced, tracked 0.26 em, siloOnSurface at 38%.
        var eyebrow = Resource(Skyline, "SkylineCollectionsGroupHeaderStyle");
        Assert.Equal("{StaticResource SkylineMono}", Setter(eyebrow, "FontFamily"));
        Assert.Equal("260", Setter(eyebrow, "CharacterSpacing"));
        Assert.Equal("#61EDEDED", Setter(eyebrow, "Foreground"));
        Assert.Equal("1", Setter(eyebrow, "MaxLines"));
        Assert.Equal("{StaticResource SkylineCollectionsEyebrowSize}", Setter(eyebrow, "FontSize"));
        Assert.Contains("public string Eyebrow => Header.ToUpperInvariant();",
            File.ReadAllText(Path.Combine(SrcRoot, "Views", "LibraryCollectionViews.cs")));

        // TVLibraryCollectionsView.swift:33-35,77-79: 130 epx to the first group, groups 22 apart, header 10 above its grid.
        var margin = ThicknessValue(Setter(eyebrow, "Margin")!);
        var card = MediaGridLayout.CardMargin(127, 190.5, 127);
        Assert.Equal(130, Thickness("SkylineLibraryCollectionsInset").Top + margin.Top);
        Assert.Equal(22, card.Bottom + margin.Top);
        Assert.Equal(10, margin.Bottom + card.Top);

        var code = File.ReadAllText(Path.Combine(SrcRoot, "LibraryCollectionsPage.xaml.cs"));
        Assert.Contains("MediaGridLayout.Measure(", code);
        Assert.Contains("MediaGridSpec.Posters", code);
        Assert.Contains("MediaGrid.Direction(e.Key)", code);
    }

    [Fact]
    public void HeadersSitAtTvosDistancesAboveTheirGrids()
    {
        var headroom = CardRailMetrics.GridTopInset;
        // PersonDetailView.swift:403,408,493: portrait block → filmography 24, title → filters 10, filters → grid 14.
        Assert.Equal(24, Double("SkylinePersonHeaderGap"));
        Assert.Equal(10, Double("SkylinePersonFilmographyGap"));
        Assert.Equal(14, Thickness("SkylinePersonHeaderMargin").Bottom + headroom);
        // TVLibraryGridView.swift:166: Library Browse's controls 16 above the grid.
        Assert.Equal(16, Thickness("SkylineLibraryBrowseControlsMargin").Bottom + headroom);
        // SiloTheme.padding 48 pt: a pushed page's title or controls 24 above its grid, History and secondary lists too.
        Assert.Equal(24, Thickness("SkylineCatalogHeaderMargin").Bottom + headroom);
        Assert.Equal(24, Thickness("SkylinePersonalGridPadding").Top + headroom);
        // WatchlistView.swift:193 / FavoritesView.swift:533: the saved lists' VStack spacing 40 pt.
        Assert.Equal(20, Thickness("SkylinePersonalControlsMargin").Bottom + headroom);
        // FavoritesView.swift:568: the media kinds 14 pt apart.
        Assert.Equal(7, Double("SkylinePersonalMediaKindGap"));

        var page = XDocument.Load(Path.Combine(XamlRoot, "CatalogGridPage.xaml"));
        var browse = page.Descendants(Ui + "VisualState").Single(state => (string?)state.Attribute(Xaml + "Name") == "LibraryBrowse");
        Assert.Contains(browse.Descendants(Ui + "Setter"), setter => (string?)setter.Attribute("Target") == "ToolbarSlot.Margin"
            && (string?)setter.Attribute("Value") == "{StaticResource SkylineLibraryBrowseControlsMargin}");
    }

    [Fact]
    public void OnlyTheLayoutMeasuresGridSlots()
    {
        foreach (var file in Directory.GetFiles(SrcRoot, "*.cs", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(SrcRoot, file).Replace('\\', '/');
            if (rel == "Services/MediaGridLayout.cs") continue;
            Assert.DoesNotContain("CatalogGridLayout.Measure(", File.ReadAllText(file));
        }
    }

    [Fact]
    public void EmptyGridsShowTvosEmptyStates()
    {
        // EmptyStateView.swift:26-47: one Path per icon, shown by state; Library Browse's Clear filters.
        var view = XDocument.Load(Path.Combine(XamlRoot, "Controls", "EmptyStateView.xaml"));
        var code = File.ReadAllText(Path.Combine(SrcRoot, "Controls", "EmptyStateView.xaml.cs"));
        foreach (var icon in Enum.GetNames<MediaGridEmptyIcon>())
        {
            var path = Named(view, icon + "Icon");
            Assert.Equal("Path", path.Name.LocalName);
            Assert.Equal("Collapsed", (string?)path.Attribute("Visibility"));
            Assert.Contains($"(MediaGridEmptyIcon.{icon}, {icon}Icon)", code);
        }
        Assert.Equal("{StaticResource SkylineGridEmptyClearStyle}", (string?)Named(view, "ClearFiltersButton").Attribute("Style"));
        Assert.Equal("Clear filters", (string?)Named(view, "ClearFiltersButton").Attribute("Content"));

        foreach (var (page, name) in new[] { ("CatalogGridPage", "EmptyState"), ("PersonPage", "EmptyWorks"), ("LibraryCollectionsPage", "EmptyState") })
        {
            Assert.Equal("EmptyStateView", Named(XDocument.Load(Path.Combine(XamlRoot, page + ".xaml")), name).Name.LocalName);
        }

        Assert.Equal(MediaGridEmptyIcon.Series, MediaGridEmptyState.Library("series").Icon);
        Assert.Equal(MediaGridEmptyIcon.Audiobooks, MediaGridEmptyState.Library("audiobook").Icon);
        Assert.Equal(MediaGridEmptyIcon.Movies, MediaGridEmptyState.Library(null).Icon);
        Assert.Equal("This library is empty", MediaGridEmptyState.Library("movie").Title);
        Assert.True(MediaGridEmptyState.LibraryNoMatches.ClearFilters);
        Assert.False(MediaGridEmptyState.NoMatches.ClearFilters);
        Assert.Equal("No titles found", MediaGridEmptyState.Filmography.Title);
        Assert.Equal("No collections yet", MediaGridEmptyState.LibraryCollections.Title);
        Assert.Equal("Row unavailable", MediaGridEmptyState.RowUnavailable.Title);
    }

    [Fact]
    public void LibrarySourcesTellAnEmptyLibraryFromHiddenTitles()
    {
        ServerAddress.TryParse("silo.example.com", out var server);
        using var client = new SiloClient(server, new ClientIdentity("d", "Test Xbox", "xbox", "Bale"), new StubHandler());
        var library = new LibraryCatalogSource("Movies", new LibraryBrowseQuery("lib", "movie", new()), client.LibraryBrowse);
        // BrowseEmptyReason.swift:15-25: without a known-empty library the no-match copy and Clear filters show.
        Assert.Equal(MediaGridEmptyState.LibraryNoMatches, library.EmptyState);

        var collection = LibraryCatalogSource.Collection("lib", "movie",
            new LibraryCollection("c", "Collection", null, false), client.LibraryBrowse);
        Assert.Equal(MediaGridEmptyState.Collection, collection.EmptyState);
        collection.SetFilter(collection.Query.Filter.ApplyFacets(new LibraryFacetSelection().Toggle(LibraryFacet.Genre, "Drama")));
        Assert.Equal(MediaGridEmptyState.NoMatches, collection.EmptyState);
    }

    private static MediaGridSpec Spec(string name) => name switch
    {
        "Posters" => MediaGridSpec.Posters,
        "Catalog" => MediaGridSpec.Catalog,
        "SavedList" => MediaGridSpec.SavedList,
        "Search" => MediaGridSpec.Search,
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    private static XElement Named(XDocument document, string name) =>
        document.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    private static XElement Resource(XDocument document, string key) =>
        document.Root!.Elements().Single(element => (string?)element.Attribute(Xaml + "Key") == key);

    private static string? Setter(XElement style, string property) =>
        (string?)style.Elements(Ui + "Setter").SingleOrDefault(setter => (string?)setter.Attribute("Property") == property)?.Attribute("Value");

    private static double Double(string key) => double.Parse(Resource(Skyline, key).Value, CultureInfo.InvariantCulture);

    private static (double Left, double Top, double Right, double Bottom) Thickness(string key) => ThicknessValue(Resource(Skyline, key).Value);

    private static (double Left, double Top, double Right, double Bottom) ThicknessValue(string value)
    {
        var parts = value.Split(',').Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        return parts.Length == 1 ? (parts[0], parts[0], parts[0], parts[0]) : (parts[0], parts[1], parts[2], parts[3]);
    }
}
