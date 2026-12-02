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
        // TVSettingsPickerSheet (TVSettingsComponents.swift:686-691, :709, :801): a 760 pt card 390-760 pt high, 30 pt
        // corners and padding, halved. Medium option labels, SemiBold and a check once selected (:897, :917-919), regular details.
        var card = Style("SkylineSettingsPickerCardStyle");
        Assert.Equal("380", Value(card, "Width"));
        Assert.Equal("195", Value(card, "MinHeight"));
        Assert.Equal("380", Value(card, "MaxHeight"));
        Assert.Equal("15", Value(card, "CornerRadius"));
        Assert.Equal("15", Value(card, "Padding"));
        var option = Style("SkylineSettingsPickerOptionStyle");
        Assert.Equal("Medium", Attribute(Named(option, "Content"), "FontWeight"));
        Assert.Equal("SemiBold", StateValue(Named(option, "Selected"), "Content.FontWeight"));
        Assert.Equal("Visible", StateValue(Named(option, "Selected"), "Check.Visibility"));
        Assert.Equal("Normal", Value(Style("SkylineSettingsPickerDetailStyle"), "FontWeight"));
        Assert.Equal("Black", StateValue(Named(option, "Focused"), "Content.Foreground"));
    }

    [Fact]
    public void PickerSheetTakesTheTvosHeaderListAndRowMetrics()
    {
        // TVSettingsPickerSheet: 42 pt Bold title over "Choose an option" 6 pt apart (:713-722), the hint 24 pt to its right
        // (:712), header / divider / list 18 pt apart (:711), rows 10 pt apart inside 8 pt sides and 4 + 8 pt ends (:754-770).
        var title = Style("SkylineSettingsPickerTitleTextStyle");
        Assert.Equal("{StaticResource SkylineSettingsPaneTitleStyle}", Attribute(title, "BasedOn"));
        Assert.Equal("21", Value(title, "FontSize"));
        Assert.Equal("3", Value(Style("SkylineSettingsPickerTitleStyle"), "Spacing"));
        Assert.Equal("12,0,0,0", Value(Style("SkylineSettingsPickerHintStyle"), "Margin"));
        Assert.Equal("0,0,0,9", Value(Style("SkylineSettingsPickerHeaderStyle"), "Margin"));
        Assert.Equal("0,0,0,9", Value(Style("SkylineSettingsPickerDividerStyle"), "Margin"));
        Assert.Equal("4,6", Value(Style("SkylineSettingsPickerOptionsStyle"), "Padding"));
        Assert.Equal("5", Value(Style("SkylineSettingsPickerOptionsStyle"), "Spacing"));
        // TVSettingsPickerOptionRow on TVSettingsPaneRowStyle (:249-262, :894-919): its text 24 / 17 pt in from the row's edge,
        // here inside the row's 1 epx border; a 27 pt label, the check 16 pt from it, the detail 3 pt under the label.
        var option = Style("SkylineSettingsPickerOptionStyle");
        Assert.Equal("11,7.5", Value(option, "Padding"));
        Assert.Equal("1", Attribute(Named(option, "Row"), "BorderThickness"));
        Assert.Equal("7", Attribute(Named(option, "Row"), "CornerRadius"));
        Assert.Equal("8,0,0,0", Attribute(Named(option, "Check"), "Margin"));
        Assert.Equal("13.5", Value(Style("SkylineSettingsPickerOptionTextStyle"), "FontSize"));
        Assert.Equal("{StaticResource SkylineSettingsRowTextStyle}", Attribute(Style("SkylineSettingsPickerOptionTextStyle"), "BasedOn"));
        Assert.Equal("0,1.5,0,0", Value(Style("SkylineSettingsPickerDetailStyle"), "Margin"));
        Assert.Equal("0.72", Value(Style("SkylineSettingsPickerDetailStyle"), "Opacity"));
        // D10 (owner, 2026-12-01): match tvOS picker text sizes (detail 10, subtitle 9.5, hint 8.5), group header 9.5 and rail description 8.
        Assert.Equal("{StaticResource SkylineSettingsSmallTextStyle}", Attribute(Style("SkylineSettingsPickerDetailStyle"), "BasedOn"));
        Assert.Equal("{StaticResource SkylineSettingsSmallTextStyle}", Attribute(Style("SkylineSettingsPickerSubtitleStyle"), "BasedOn"));
        Assert.Equal("{StaticResource SkylineSettingsSmallTextStyle}", Attribute(Style("SkylineSettingsPickerHintTextStyle"), "BasedOn"));
        Assert.Equal("10", Resource("SkylineSettingsPickerDetailSize").Value);
        Assert.Equal("9.5", Resource("SkylineSettingsPickerSubtitleSize").Value);
        Assert.Equal("8.5", Resource("SkylineSettingsPickerHintSize").Value);
        Assert.Equal("9.5", Resource("SkylineSettingsGroupHeaderSize").Value);
        Assert.Equal("8", Resource("SkylineSettingsRailDescriptionSize").Value);
    }

    [Fact]
    public void PanesStackGroupsAsTheTvosPaneVStack()
    {
        // A tvOS pane is one VStack(spacing: 8) (TVGeneralSettingsView.swift:28 and the other panes) whose section headers add
        // 26 / 6 pt (TVSettingsComponents.swift:439-441): groups and rows 4 apart, a header 13 above and 3 below its text.
        Assert.Equal("4", Value(Style("SkylineSettingsGroupsStyle"), "Spacing"));
        Assert.Equal("4", Value(Style("SkylineSettingsGroupStyle"), "Spacing"));
        Assert.Equal("12,13,0,3", Value(Style("SkylineSettingsGroupHeaderStyle"), "Margin"));
        // The pane header sits 8 + 18 pt above the rows in Settings (TVSettingsView.swift:428-432), 10 + 8 pt in Settings ›
        // Accounts (TVAccountsSettingsView.swift:37-39).
        Assert.Equal("0,0,0,13", Value(Style("SkylineSettingsPaneHeaderStyle"), "Margin"));
        var accounts = Style("SkylineAccountsPaneHeaderStyle");
        Assert.Equal("{StaticResource SkylineSettingsPaneHeaderStyle}", Attribute(accounts, "BasedOn"));
        Assert.Equal("0,0,0,9", Value(accounts, "Margin"));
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
