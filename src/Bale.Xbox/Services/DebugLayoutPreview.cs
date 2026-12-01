#if DEBUG_SERVER
using Bale.Xbox.Controls;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox.Services;

/// <summary>Persists the layout comparison switches and applies them before the first page loads.</summary>
internal static class DebugLayoutPreview
{
    private const string MarginKey = "debug.layout.margin";
    private const string LandingOffsetKey = "debug.layout.landingOffset";

    private static string _activeMargin = "default";
    private static string _activeOffset = "0";
    private static string SavedMargin => ReadSaved(MarginKey, "default");
    private static string SavedOffset => ReadSaved(LandingOffsetKey, "0");

    private static string ReadSaved(string key, string fallback) =>
        ApplicationData.Current.LocalSettings.Values.TryGetValue(key, out var value) && value is string saved ? saved : fallback;

    internal static void ApplySaved(Func<ResourceDictionary> getResources)
    {
        var margin = SavedMargin;
        var offset = SavedOffset;
        if (margin is not ("tvos" or "48") && offset != "28")
            return;

        try
        {
            // Pages search the last app-level merged dictionary first. Skyline's own styles still
            // resolve tokens in their source dictionary, so shadow those styles with typed setters.
            // Build the overlay before attaching it so a failed style lookup leaves the default layout.
            var resources = getResources();
            var preview = new ResourceDictionary();
            void Override(string key, object value) => preview.Add(key, value);

            void OverrideInset(string key, Thickness value, Type targetType, DependencyProperty property, params string[] styleKeys)
            {
                Override(key, value);
                foreach (var styleKey in styleKeys)
                {
                    if (resources[styleKey] is not Style basedOn)
                        throw new InvalidOperationException($"Skyline layout style is missing: {styleKey}");

                    var style = new Style(targetType) { BasedOn = basedOn };
                    style.Setters.Add(new Setter(property, value));
                    preview.Add(styleKey, style);
                }
            }

            if (margin is "tvos" or "48")
            {
                double chrome = margin == "48" ? 48 : 44;
                double content = margin == "48" ? 48 : 40;
                Override("SkylineSafeXChrome", chrome);
                Override("SkylineSafeXContent", content);
                Override("SkylineTopBarInset", new Thickness(chrome, 28, chrome, 0));
                OverrideInset("SkylineProfilePanelInset", new Thickness(0, 66, chrome, 0),
                    typeof(SkylinePanel), FrameworkElement.MarginProperty, "SkylineProfilePanelStyle");
                Override("SkylineMarqueeInset", new Thickness(chrome, 0, 0, 0));
                OverrideInset("SkylineBrowseRailInset", new Thickness(content, 7, content, 7),
                    typeof(ListView), RailLayout.ContentInsetProperty, "SkylineBrowseRailStyle");
                OverrideInset("SkylineBrowseHeaderInset", new Thickness(content, 0, content, 4),
                    typeof(Grid), FrameworkElement.MarginProperty, "SkylineBrowseHeaderStyle");
                OverrideInset("SkylineRequestsRailInset", new Thickness(chrome, 7, chrome, 7),
                    typeof(ListView), RailLayout.ContentInsetProperty, "SkylineRequestRailStyle");
                OverrideInset("SkylineRequestsHeaderInset", new Thickness(chrome, 0, chrome, 4),
                    typeof(Grid), FrameworkElement.MarginProperty, "SkylineRequestsHeaderStyle");
                OverrideInset("SkylineRequestMarqueeInset", new Thickness(chrome, 70, 0, 0),
                    typeof(StackPanel), FrameworkElement.MarginProperty, "SkylineRequestMarqueeStyle", "SkylineRequestPreviewSkeletonStyle");
                OverrideInset("SkylineRequestSkeletonRowInset", new Thickness(chrome, 270, 0, 0),
                    typeof(StackPanel), FrameworkElement.MarginProperty, "SkylineRequestSkeletonRowStyle");
                OverrideInset("SkylineRequestToastInset", new Thickness(chrome, 0, chrome, 20),
                    typeof(Border), FrameworkElement.MarginProperty, "SkylineRequestToastStyle");
                OverrideInset("SkylineSettingsLayoutInset", new Thickness(chrome, 40, chrome, 40),
                    typeof(Grid), Grid.PaddingProperty, "SkylineSettingsLayoutStyle");
                OverrideInset("SkylineCalendarSafeInset", new Thickness(content, 0, content, 0),
                    typeof(TextBlock), FrameworkElement.MarginProperty, "SkylineCalendarHeaderStyle");
                OverrideInset("SkylineCalendarRailInset", new Thickness(content, 8, content, 4),
                    typeof(ListView), RailLayout.ContentInsetProperty, "SkylineCalendarCardRailStyle");
                Override("SkylineCalendarEmptyMessageInset", new Thickness(content, 32, content, 0));
                // A grid container already contributes the final 20 epx horizontal gap.
                // Library Browse uses that edge for the alphabet rail.
                Override("SkylineLibraryBrowseGridPadding", new Thickness(content, 108, 20, 40));
                OverrideInset("SkylineLibraryCollectionsInset", new Thickness(content, 94, content - 20, 40),
                    typeof(ScrollViewer), Control.PaddingProperty, "SkylineCollectionsScrollerStyle");
                Override("SkylinePersonalInlineGridPadding", new Thickness(content, 12, content - 20, 24));
                OverrideInset("SkylinePersonalFallbackCaptionInset", new Thickness(content, 94, content, 0),
                    typeof(TextBlock), FrameworkElement.MarginProperty, "SkylinePersonalFallbackCaptionStyle");
                Override("SkylinePersonPagePadding", new Thickness(content, 24, content - 20, 36));
                Override("SkylineProfilesPickerInset", new Thickness(content, 30, content, 30));
                OverrideInset("SkylineProfileEditorInset", new Thickness(content, 30, content, 0),
                    typeof(Grid), FrameworkElement.MarginProperty, "SkylineProfileEditorLayoutStyle");
            }

            if (offset == "28")
                Override("SkylineLandingOffset", new Thickness(0, 28, 0, 0));

            resources.MergedDictionaries.Add(preview);
            _activeMargin = margin;
            _activeOffset = offset;
            Log.Info($"Debug layout preview applied: margin={_activeMargin} landing-offset={_activeOffset}");
        }
        catch (Exception ex)
        {
            Log.Error("Debug layout preview", ex);
        }
    }

    internal static string Describe() =>
        $"layout active: margin={_activeMargin} landing-offset={_activeOffset}\n" +
        $"layout next launch: margin={SavedMargin} landing-offset={SavedOffset}\n";

    internal static bool TrySet(IReadOnlyDictionary<string, string> query)
    {
        var values = ApplicationData.Current.LocalSettings.Values;
        if (query.Count == 1 && query.GetValueOrDefault("reset") == "1")
        {
            values.Remove(MarginKey);
            values.Remove(LandingOffsetKey);
            return true;
        }

        if (query.Count == 0 || query.Any(option => option.Key switch
        {
            "margin" => option.Value is not ("tvos" or "48"),
            "landing-offset" => option.Value is not ("0" or "28"),
            _ => true,
        }))
            return false;

        if (query.TryGetValue("margin", out var margin)) values[MarginKey] = margin;
        if (query.TryGetValue("landing-offset", out var offset)) values[LandingOffsetKey] = offset;
        return true;
    }
}
#endif
