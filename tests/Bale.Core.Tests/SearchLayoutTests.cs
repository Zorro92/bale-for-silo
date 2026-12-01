using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Bale.Xbox.Services;
using Bale.Xbox.Views;

namespace Bale.Core.Tests;

/// <summary>Search's result grid geometry; declarative guards over the XAML and code, not a UWP render check.</summary>
public class SearchLayoutTests
{
    private static readonly XNamespace Ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XDocument Page = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "SearchPage.xaml"));

    private static readonly XDocument Theme = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Skyline.xaml"));

    [Fact]
    public void TvosSearchCardsFitSixColumnsInsideTheTitleSafeInsets()
    {
        // D5: tvOS's 110 epx Search posters with 20 / 30 epx gaps (SearchView.swift:281-291; TVCatalogGrid.swift:41-42,50-61),
        // as many columns as fit. Inside Bale's 48 epx sides that is six; tvOS's narrower full-screen column fits five.
        var code = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "SearchPage.xaml.cs"));
        var padding = Thickness(Attribute(Named("Results"), "Padding"));
        var pageWidth = Constant(code, "LayoutWidth");
        var slot = MediaGridLayout.Measure(pageWidth - padding.Left - padding.Right, MediaGridSpec.Search);

        Assert.Contains("MediaGrid.Attach(Results, _cards, MediaGridSpec.Search);", code);
        Assert.Contains("_results.Measure(LayoutWidth);", code);
        Assert.Equal(960, pageWidth);
        Assert.Equal(48, padding.Left);
        // The last container's trailing column gap belongs to the viewport.
        Assert.Equal(48, padding.Right + MediaGridLayout.ColumnGap);
        Assert.Equal(6, slot.Columns);
        Assert.Equal(110, slot.CardWidth);
        Assert.Equal(147, slot.ItemWidth);
        // Each 110 epx card is centred in its 127 epx column, as tvOS centres fixed cards in flexible columns.
        var margin = MediaGridLayout.CardMargin(slot.CardWidth, 165, slot.ColumnWidth);
        Assert.Equal(8.5, margin.Left);
        Assert.Equal(8.5, margin.Right);
        Assert.Equal(48 + 8.5, padding.Left + margin.Left);
        // Whole-pixel slots leave the 2 epx spare on the right: the sixth poster ends 58.5 epx from the edge.
        Assert.Equal(48 + 2 + 8.5, pageWidth - (padding.Left + slot.Columns * slot.ItemWidth - MediaGridLayout.ColumnGap) + margin.Right);
        Assert.True(padding.Left + slot.Columns * slot.ItemWidth <= pageWidth - padding.Right);

        // tvOS's own column (a 1600 pt column inside 110 pt safe pads, less 48 pt padding: 752 epx) fits five.
        Assert.Equal(5, MediaGridLayout.Measure(752 + MediaGridLayout.ColumnGap, MediaGridSpec.Search).Columns);
    }

    [Fact]
    public void ResultsUseTheSharedGridAndItsCardsAndGaps()
    {
        var results = Named("Results");
        Assert.Equal("{StaticResource SkylineMediaGridStyle}", (string?)results.Attribute("Style"));
        foreach (var local in new[] { "ItemTemplate", "ItemContainerStyle", "ItemsPanel" })
        {
            Assert.Null(results.Attribute(local));
            Assert.Null(results.Element(Ui + $"GridView.{local}"));
        }

        // SearchView.swift:274-279: the result count sits 24 epx above the grid, less the cards' focus headroom.
        var status = Thickness(Attribute(Named("Status"), "Margin"));
        Assert.Equal(24, status.Bottom + MediaGridLayout.Headroom(165));
    }

    [Fact]
    public void ThePeopleRailStillSpansThePage()
    {
        var padding = Thickness(Attribute(Named("Results"), "Padding"));
        var people = Thickness(Attribute(Named("PeopleSection"), "Margin"));
        Assert.Equal(-padding.Left, people.Left);
        Assert.Equal(-padding.Right, people.Right);

        var style = Resource("SkylineSearchPeopleRailStyle");
        var setter = style.Elements(Ui + "Setter").Single(element =>
            (string?)element.Attribute("Property") == "services:RailLayout.ContentInset");
        Assert.Equal((48d, 12d, 48d, 4d), Thickness(Attribute(setter, "Value")));
    }

    private static XElement Named(string name) =>
        Page.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    private static string Attribute(XElement element, string name) => (string?)element.Attribute(name)
        ?? throw new InvalidOperationException($"{element.Name.LocalName} has no {name}");

    private static XElement Resource(string key) =>
        Theme.Root!.Elements().Single(element => (string?)element.Attribute(Xaml + "Key") == key);

    private static double Constant(string code, string name) => double.Parse(
        Regex.Match(code, $@"const (?:int|double) {name} = ([0-9.]+);").Groups[1].Value, CultureInfo.InvariantCulture);

    private static (double Left, double Top, double Right, double Bottom) Thickness(string value)
    {
        const string prefix = "{StaticResource ";
        if (value.StartsWith(prefix, StringComparison.Ordinal)) value = Resource(value[prefix.Length..^1]).Value;
        var parts = value.Split(',').Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        return (parts[0], parts[1], parts[2], parts[3]);
    }
}
