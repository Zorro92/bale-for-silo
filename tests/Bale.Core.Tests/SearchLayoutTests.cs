using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Bale.Core.Browse;

namespace Bale.Core.Tests;

/// <summary>Search's result grid geometry; declarative guards over the XAML and code, not a UWP render check.</summary>
public class SearchLayoutTests
{
    private static readonly XNamespace Ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XDocument Page = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "SearchPage.xaml"));

    private static readonly XDocument Theme = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Skyline.xaml"));

    [Fact]
    public void SixWholeSlotsFitInsideTheTitleSafeInsets()
    {
        var code = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "SearchPage.xaml.cs"));
        var padding = Thickness(Attribute(Named("Results"), "Padding"));
        var gap = Thickness(ItemContainerMargin()).Right;
        var pageWidth = Constant(code, "LayoutWidth");
        var columns = (int)Constant(code, "Columns");
        var available = pageWidth - padding.Left - padding.Right;
        var layout = CatalogGridLayout.Measure(available, columns, gap);

        Assert.Contains("CatalogGridLayout.Measure(LayoutWidth - Results.Padding.Left - Results.Padding.Right,", code);
        Assert.Equal(960, pageWidth);
        Assert.Equal(6, columns);
        Assert.Equal(14, gap);
        Assert.Equal(gap, Constant(code, "ItemRightMargin"));
        Assert.Equal(48, padding.Left);
        // ItemsWrapGrid includes the last container's trailing gap in the viewport.
        Assert.Equal(48, padding.Right + gap);
        Assert.Equal(columns, Math.Floor(available / layout.ItemWidth));
        Assert.Equal(132, layout.CardWidth);
        Assert.Equal(198, layout.CardWidth * Constant(code, "PosterAspect"));
        Assert.Equal(50, pageWidth - (padding.Left + columns * layout.ItemWidth - gap));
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

    private static string ItemContainerMargin() => Attribute(Named("Results")
        .Element(Ui + "GridView.ItemContainerStyle")!.Element(Ui + "Style")!.Elements(Ui + "Setter")
        .Single(setter => (string?)setter.Attribute("Property") == "Margin"), "Value");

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
