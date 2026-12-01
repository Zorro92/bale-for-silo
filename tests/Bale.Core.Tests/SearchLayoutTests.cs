using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Bale.Core.Tests;

/// <summary>Search's result grid geometry; declarative guards over the XAML and code, not a UWP render check.</summary>
public class SearchLayoutTests
{
    private static readonly XNamespace Ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XDocument Page = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "SearchPage.xaml"));

    /// <summary>Bale lays out at 960×540 effective pixels (AGENTS.md, unit mapping).</summary>
    private const double PageWidth = 960;

    [Fact]
    public void SixColumnsEndAsFarFromTheRightEdgeAsTheFirstStartsFromTheLeft()
    {
        var padding = Thickness(Attribute(Named("Results"), "Padding"));
        // ItemsWrapGrid's cells include each container's margin, the last column's trailing gap too.
        var gap = Thickness(ItemContainerMargin()).Right;
        var (width, height) = PosterSize();

        var columns = Math.Floor((PageWidth - padding.Left - padding.Right) / (width + gap));
        var lastRight = padding.Left + columns * (width + gap) - gap;
        // Both official apps show six columns at 1080p, as Bale has since 9ec3fd1.
        Assert.Equal(6, columns);
        // SearchView.swift's balanced horizontal inset: the sixth poster ends 40 epx from the edge.
        Assert.Equal(padding.Left, PageWidth - lastRight);
        Assert.Equal(width * 1.5, height);
    }

    [Fact]
    public void ThePosterIsTheOfficialAdaptiveCellAcrossTheBalancedRow()
    {
        // TvSearchScreen.kt: GridCells.Adaptive(132.dp), 14.dp apart, each card filling its cell (TvCatalogGrid fillWidth).
        const double minimumCell = 132;
        var spacing = Thickness(ItemContainerMargin()).Right;
        var row = PageWidth - 2 * Thickness(Attribute(Named("Results"), "Padding")).Left;
        var columns = Math.Floor((row + spacing) / (minimumCell + spacing));
        Assert.Equal(14, spacing);
        Assert.Equal(6, columns);
        Assert.Equal((row - (columns - 1) * spacing) / columns, PosterSize().Width);
    }

    [Fact]
    public void ThePeopleRailStillSpansThePage()
    {
        // The nested rail cancels both grid paddings, so only its own 40 epx insets place the portraits.
        var padding = Thickness(Attribute(Named("Results"), "Padding"));
        var people = Thickness(Attribute(Named("PeopleSection"), "Margin"));
        Assert.Equal(-padding.Left, people.Left);
        Assert.Equal(-padding.Right, people.Right);
    }

    private static XElement Named(string name) =>
        Page.Descendants().Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    private static string Attribute(XElement element, string name) => (string?)element.Attribute(name)
        ?? throw new InvalidOperationException($"{element.Name.LocalName} has no {name}");

    private static string ItemContainerMargin() => Attribute(Named("Results")
        .Element(Ui + "GridView.ItemContainerStyle")!.Element(Ui + "Style")!.Elements(Ui + "Setter")
        .Single(setter => (string?)setter.Attribute("Property") == "Margin"), "Value");

    private static (double Width, double Height) PosterSize()
    {
        var code = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "SearchPage.xaml.cs"));
        return (Constant(code, "PosterWidth"), Constant(code, "PosterHeight"));
    }

    private static double Constant(string code, string name) => double.Parse(
        Regex.Match(code, $@"const double {name} = ([0-9.]+);").Groups[1].Value, CultureInfo.InvariantCulture);

    private static (double Left, double Top, double Right, double Bottom) Thickness(string value)
    {
        var parts = value.Split(',').Select(part => double.Parse(part, CultureInfo.InvariantCulture)).ToArray();
        return (parts[0], parts[1], parts[2], parts[3]);
    }
}
