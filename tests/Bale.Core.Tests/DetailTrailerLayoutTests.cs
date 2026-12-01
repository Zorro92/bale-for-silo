using System.Xml.Linq;
using Bale.Xbox.Services;

namespace Bale.Core.Tests;

public sealed class DetailTrailerLayoutTests
{
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void TrailersKeepTheirRestingSizeAndShowAFocusRing()
    {
        // TVMovieDetailView.swift:465 and TVSeriesDetailView.swift:1474 both pass 1.0.
        Assert.Equal(1, CardRailMetrics.TrailerScale);
        var detail = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "DetailPage.xaml"));
        var template = detail.Descendants().Single(element => (string?)element.Attribute(Xaml + "Key") == "TrailerTemplate");
        Assert.DoesNotContain(template.DescendantsAndSelf(), element => element.Attributes()
            .Any(attribute => attribute.Name.LocalName is "Scale" or "ScaleTransition"));
        Assert.Contains(template.Descendants(), element => (string?)element.Attribute(Xaml + "Name") == "TrailerFocusRing");

        var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", "DetailPage.Sections.cs"));
        var focus = source[source.IndexOf("private static void ApplyTrailerFocus", StringComparison.Ordinal)..];
        Assert.DoesNotContain("ScaleTransition", focus);
    }
}
