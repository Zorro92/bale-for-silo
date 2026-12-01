using System.Xml.Linq;

namespace Bale.Core.Tests;

/// <summary>Declarative Settings parity guards; these do not compile XAML or verify Xbox focus.</summary>
public class SettingsChromeTests
{
    private static readonly XNamespace Ui = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
    private static readonly XNamespace Xaml = "http://schemas.microsoft.com/winfx/2006/xaml";
    private static readonly XDocument Theme = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Skyline.xaml"));

    [Fact]
    public void SplitPaneUsesTitleSafeSidesAndKeepsOfficialPaneGeometry()
    {
        // TvSettingsScreen.kt: 40dp vertical padding, 245dp rail, 26dp gap, 540dp detail rows.
        Assert.Equal("{ThemeResource SkylineSettingsLayoutInset}", Value(Style("SkylineSettingsLayoutStyle"), "Padding"));
        Assert.Equal("48,40,48,40", Style("SkylineSettingsLayoutInset").Value);
        Assert.Equal("245", Resource("SkylineSettingsRailWidth").Value);
        Assert.Equal("26,0,0,0", Resource("SkylineSettingsPaneInset").Value);
        Assert.Equal("540", Value(Style("SkylineSettingsGroupsStyle"), "Width"));
        Assert.Equal("Left", Value(Style("SkylineSettingsGroupsStyle"), "HorizontalAlignment"));
        Assert.Equal("50", Value(Style("SkylineSettingsCategoryStyle"), "Height"));
        Assert.Equal("38", Value(Style("SkylineSettingsValueRowStyle"), "Height"));
        Assert.Equal("20.64", Value(Style("SkylineSettingsTitleStyle"), "FontSize")); // 24sp × 0.86.
        Assert.Equal("18.06", Value(Style("SkylineSettingsPaneTitleStyle"), "FontSize")); // 21sp × 0.86.
        Assert.Equal("12.9", Value(Style("SkylineSettingsRowTextStyle"), "FontSize")); // 15sp × 0.86.
        Assert.Equal("12.04", Value(Style("SkylineSettingsSmallTextStyle"), "FontSize")); // 14sp × 0.86.
    }

    [Fact]
    public void RailFooterAddsTheTvosInnerBottomInset()
    {
        // TVSettingsView.swift's 24pt rail padding is separate from the outer safe-area inset.
        Assert.Equal("0,0,0,12", Value(Style("SkylineSettingsRailStyle"), "Padding"));
        Assert.Equal("12,6,0,0", Value(Style("SkylineSettingsVersionStyle"), "Margin"));
    }

    [Fact]
    public void CategorySelectionAndFocusUseSeparateFlatPlatters()
    {
        // TvSettingsCategoryRow: selected fill/border, then on-surface focus with dark content, no zoom.
        var category = Style("SkylineSettingsCategoryStyle");
        Assert.Equal("{StaticResource SkylineChromeSelected}", Attribute(Named(category, "SelectedFill"), "Background"));
        Assert.Equal("1", StateValue(Named(category, "Checked"), "SelectedFill.Opacity"));
        Assert.Equal("{StaticResource SkylinePrimary}", Attribute(Named(category, "FocusedFill"), "Background"));
        var focused = Named(category, "Focused");
        Assert.Equal("1", StateValue(focused, "FocusedFill.Opacity"));
        foreach (var target in new[] { "Title.Foreground", "Description.Foreground", "GeneralGlyph.Fill", "PlaybackGlyph.Fill", "SubtitlesGlyph.Fill",
            "ServerGlyph.Fill" })
            Assert.Equal("Black", StateValue(focused, target));
        Assert.DoesNotContain(focused.Descendants(Ui + "Setter"), setter =>
            ((string?)setter.Attribute("Target"))?.Contains("Scale", StringComparison.Ordinal) == true);
        Assert.Equal("12.9", Attribute(Named(category, "Title"), "FontSize"));
        Assert.Equal("0.62", Attribute(Named(category, "Description"), "Opacity"));
    }

    [Fact]
    public void RailRowsSpanTheRail()
    {
        // TvSettingsScreen.kt SettingsRailCategoryRow and SettingsRailActionRow (Sign Out): fillMaxWidth() in the 245dp
        // rail. A ToggleButton or Button defaults to Left, as wide as its own text; the account row's base stretches too.
        Assert.Equal("Stretch", Value(Style("SkylineSettingsCategoryStyle"), "HorizontalAlignment"));
        Assert.Equal("Stretch", Value(Style("SkylineSettingsSignOutStyle"), "HorizontalAlignment"));
        Assert.Equal("Stretch", Value(Style("SkylineSettingsValueRowStyle"), "HorizontalAlignment"));
        Assert.Equal("{StaticResource SkylineSettingsValueRowStyle}", Attribute(Style("SkylineSettingsAccountButtonStyle"), "BasedOn"));
    }

    [Fact]
    public void CategoryChecksSitInTheStatesUwpsToggleButtonVisits()
    {
        // WinUI ToggleButton_Partial.cpp ChangeVisualState: checked goes to Checked / CheckedPointerOver / CheckedPressed /
        // CheckedDisabled, unchecked to Normal / PointerOver / Pressed / Disabled, all in CommonStates, never to an
        // "Unchecked" state. A separate check group therefore kept every category ever selected on its selected platter.
        var category = Style("SkylineSettingsCategoryStyle");
        var common = Named(category, "CommonStates");
        Assert.Equal(["Normal", "PointerOver", "Pressed", "Disabled", "Checked", "CheckedPointerOver", "CheckedPressed", "CheckedDisabled"],
            common.Elements(Ui + "VisualState").Select(state => (string?)state.Attribute(Xaml + "Name")));
        Assert.DoesNotContain(category.Descendants(Ui + "VisualState"), state =>
            ((string?)state.Attribute(Xaml + "Name"))?.StartsWith("Unchecked", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(category.Descendants(Ui + "VisualStateGroup"), group => (string?)group.Attribute(Xaml + "Name") == "CheckStates");
        foreach (var name in new[] { "Checked", "CheckedPointerOver", "CheckedPressed", "CheckedDisabled" })
            Assert.Equal("1", StateValue(Named(category, name), "SelectedFill.Opacity"));
        foreach (var name in new[] { "Normal", "PointerOver", "Pressed", "Disabled" })
            Assert.Empty(Named(category, name).Descendants(Ui + "Setter"));
        // The focus platter is drawn over the selected one, so the focused category shows focus, selected or not.
        var layers = Named(category, "SelectedFill").Parent!.Elements().Select(element => (string?)element.Attribute(Xaml + "Name")).ToList();
        Assert.True(layers.IndexOf("SelectedFill") < layers.IndexOf("FocusedFill"));
    }

    [Fact]
    public void PolicyPickerShowsSelectionWithoutChangingDescriptionWeight()
    {
        // TvSettingsPickerSheet: 380dp/460dp card, semibold selected title and check, regular details.
        Assert.Equal("380", Value(Style("SkylineSettingsPickerCardStyle"), "Width"));
        Assert.Equal("460", Value(Style("SkylineSettingsPickerCardStyle"), "MaxHeight"));
        var option = Style("SkylineSettingsPickerOptionStyle");
        Assert.Equal("Normal", Attribute(Named(option, "Content"), "FontWeight"));
        Assert.Equal("SemiBold", StateValue(Named(option, "Selected"), "Content.FontWeight"));
        Assert.Equal("Visible", StateValue(Named(option, "Selected"), "Check.Visibility"));
        Assert.Equal("Normal", Value(Style("SkylineSettingsPickerDetailStyle"), "FontWeight"));
        Assert.Equal("Black", StateValue(Named(option, "Focused"), "Content.Foreground"));
    }

    [Fact]
    public void HomeEditorKeepsOfficialColumnAndCompactControls()
    {
        // TvHomeSectionsEditor.kt: 560dp column includes 36dp side padding; 38dp buttons scale 1.04.
        Assert.Equal("560", Value(Style("SkylineHomeSectionsEditorStyle"), "MaxWidth"));
        Assert.Equal("36,18", Value(Style("SkylineHomeSectionsEditorStyle"), "Padding"));
        Assert.Equal("18.92", Value(Style("SkylineHomeSectionsTitleStyle"), "FontSize")); // 22sp × 0.86.
        Assert.Equal("15.48", Value(Style("SkylineHomeSectionsToolbarTitleStyle"), "LineHeight"));
        Assert.Equal("14.62", Value(Style("SkylineHomeSectionsToolbarDescriptionStyle"), "LineHeight"));
        Assert.Equal("0.42", Value(Style("SkylineHiddenHomeSectionCaptionStyle"), "Opacity"));
        Assert.Equal("100", Value(Style("SkylineHomeSectionsMessageBoxStyle"), "Height"));
        Assert.Equal("Top", Value(Style("SkylineHomeSectionsMessageBoxStyle"), "VerticalAlignment"));
        Assert.Equal("38", Value(Style("SkylineHomeSectionsButtonStyle"), "Height"));
        var button = Style("SkylineHomeSectionIconButtonStyle");
        Assert.Equal("38", Value(button, "Width"));
        Assert.Equal("6", Attribute(Named(button, "Row"), "CornerRadius"));
        var viewport = button.Descendants(Ui + "Viewbox").Single();
        Assert.Equal("18", Attribute(viewport, "Width"));
        Assert.Equal("18", Attribute(viewport, "Height"));
        Assert.Equal("24", Attribute(Named(button, "Glyphs"), "Width"));
        Assert.Equal("0.28", StateValue(Named(button, "Disabled"), "Glyphs.Opacity"));
        Assert.Equal("1.04", StateValue(Named(button, "Focused"), "Lift.ScaleX"));
        Assert.Equal("1.04", StateValue(Named(button, "Focused"), "Lift.ScaleY"));
    }

    [Theory]
    [InlineData("SkylineSettingsValueRowStyle")]
    [InlineData("SkylineSettingsPickerOptionStyle")]
    [InlineData("SkylineHomeSectionsButtonStyle")]
    public void ElementContentHasOnlyOnePresenterAndNoImplicitTemplateTransitions(string key)
    {
        // AGENTS.md Native AOT rules: element content cannot have two parents; transitions crash.
        var style = Style(key);
        Assert.Single(style.Descendants(Ui + "ContentPresenter"));
        Assert.DoesNotContain(style.Descendants(), element =>
            element.Name.LocalName is "BrushTransition" or "ScalarTransition");
    }

    [Fact]
    public void EverySettingsAndHomeEditorStaticResourceExistsInSkyline()
    {
        var resources = Theme.Root!.Elements().Select(element => (string?)element.Attribute(Xaml + "Key"))
            .Where(key => key is not null).ToHashSet(StringComparer.Ordinal);
        var settings = Theme.Root.Elements().Where(element =>
        {
            var key = (string?)element.Attribute(Xaml + "Key");
            return key is not null && (key.StartsWith("SkylineSettings", StringComparison.Ordinal)
                || key.StartsWith("SkylineHomeSection", StringComparison.Ordinal)
                || key == "SkylineHiddenHomeSectionCaptionStyle");
        });
        foreach (var attribute in settings.SelectMany(element => element.DescendantsAndSelf().Attributes()))
        {
            const string prefix = "{StaticResource ";
            if (!attribute.Value.StartsWith(prefix, StringComparison.Ordinal)) continue;
            Assert.Contains(attribute.Value[prefix.Length..^1], resources);
        }
    }

    private static XElement Resource(string key) => Theme.Root!.Elements()
        .Single(element => (string?)element.Attribute(Xaml + "Key") == key);

    private static XElement Style(string key) => Resource(key);

    private static XElement Named(XElement parent, string name) => parent.Descendants()
        .Single(element => (string?)element.Attribute(Xaml + "Name") == name);

    private static string Attribute(XElement element, string name) => (string)element.Attribute(name)!;

    private static string Value(XElement style, string property) => Attribute(style.Elements(Ui + "Setter")
        .Single(setter => (string?)setter.Attribute("Property") == property), "Value");

    private static string StateValue(XElement state, string target) => Attribute(state.Descendants(Ui + "Setter")
        .Single(setter => (string?)setter.Attribute("Target") == target), "Value");
}
