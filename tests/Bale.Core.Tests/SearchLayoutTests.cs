using System.Globalization;
using System.Xml.Linq;
using Bale.Core.Browse;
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
    public void SearchUsesTheSharedSixPosterFrame()
    {
        var code = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "SearchPage.xaml.cs"));
        var padding = Thickness(Attribute(Named("Results"), "Padding"));
        var slot = MediaGridLayout.Measure(RailSlotLayout.XboxCanvasWidth - padding.Left - padding.Right, MediaGridSpec.Search);

        Assert.Contains("MediaGrid.Attach(Results, _cards, MediaGridSpec.Search, routed: true);", code);
        Assert.Contains("_results.Measure(RailSlotLayout.XboxCanvasWidth);", code);
        Assert.Equal((58d, 2d, 38d, 40d), padding);
        Assert.Equal(RailSlotLayout.Calendar, slot);
        Assert.Equal(902, padding.Left + slot.FrameWidth);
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
        Assert.Equal(24, status.Bottom + MediaGridLayout.Headroom(MediaGridSpec.Search.Frame.CardHeight));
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
        Assert.Equal((48d, 6d, 48d, 6d), Thickness(Attribute(setter, "Value")));
    }

    private static XElement Named(string name) =>
        Page.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    private static string Attribute(XElement element, string name) => (string?)element.Attribute(name)
        ?? throw new InvalidOperationException($"{element.Name.LocalName} has no {name}");

    private static XElement Resource(string key) =>
        Theme.Root!.Elements().Single(element => (string?)element.Attribute(Xaml + "Key") == key);

    private static (double Left, double Top, double Right, double Bottom) Thickness(string value)
    {
        const string prefix = "{StaticResource ";
        if (value.StartsWith(prefix, StringComparison.Ordinal)) value = Resource(value[prefix.Length..^1]).Value;
        var parts = value.Split(',').Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        return (parts[0], parts[1], parts[2], parts[3]);
    }
}
