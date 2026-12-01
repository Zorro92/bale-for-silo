#if DEBUG_SERVER
using Windows.Storage;
using Windows.UI.Xaml;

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
        _activeMargin = SavedMargin;
        _activeOffset = SavedOffset;
        // Nothing saved: never touch Application.Resources at all (a default launch behaves like a shipping one).
        if (_activeMargin is not ("tvos" or "48") && _activeOffset != "28")
            return;

        try
        {
            // Skyline styles can resolve their own dictionary first. Publish the same values there and
            // at application scope in OnLaunched before loading pages. Write only typed values, with no
            // style lookups, and tolerate an empty MergedDictionaries collection.
            var resources = getResources();
            var skyline = resources.MergedDictionaries.Count > 0 ? resources.MergedDictionaries[0] : null;
            void Override(string key, object value)
            {
                if (skyline is not null) skyline[key] = value;
                resources[key] = value;
            }

            if (_activeMargin is "tvos" or "48")
            {
                double chrome = _activeMargin == "48" ? 48 : 44;
                double content = _activeMargin == "48" ? 48 : 40;
                Override("SkylineSafeXChrome", chrome);
                Override("SkylineSafeXContent", content);
                Override("SkylineTopBarInset", new Thickness(chrome, 28, chrome, 0));
                Override("SkylineProfilePanelInset", new Thickness(0, 66, chrome, 0));
                Override("SkylineMarqueeInset", new Thickness(chrome, 0, 0, 0));
                Override("SkylineBrowseRailInset", new Thickness(content, 7, content, 7));
                Override("SkylineBrowseHeaderInset", new Thickness(content, 0, content, 4));
                Override("SkylineRequestsRailInset", new Thickness(chrome, 7, chrome, 7));
                Override("SkylineRequestsHeaderInset", new Thickness(chrome, 0, chrome, 4));
                Override("SkylineRequestMarqueeInset", new Thickness(chrome, 70, 0, 0));
                Override("SkylineRequestSkeletonRowInset", new Thickness(chrome, 270, 0, 0));
                Override("SkylineRequestToastInset", new Thickness(chrome, 0, chrome, 20));
                Override("SkylineSettingsLayoutInset", new Thickness(chrome, 40, chrome, 40));
                Override("SkylineCalendarSafeInset", new Thickness(content, 0, content, 0));
                Override("SkylineCalendarRailInset", new Thickness(content, 8, content, 4));
                Override("SkylineCalendarEmptyMessageInset", new Thickness(content, 32, content, 0));
                // A grid container already contributes the final 20 epx horizontal gap.
                // Library Browse uses that edge for the alphabet rail.
                Override("SkylineLibraryBrowseGridPadding", new Thickness(content, 108, 20, 40));
                Override("SkylineLibraryCollectionsInset", new Thickness(content, 94, content - 20, 40));
                Override("SkylinePersonalInlineGridPadding", new Thickness(content, 12, content - 20, 24));
                Override("SkylinePersonalFallbackCaptionInset", new Thickness(content, 94, content, 0));
                Override("SkylinePersonPagePadding", new Thickness(content, 24, content - 20, 36));
                Override("SkylineProfilesPickerInset", new Thickness(content, 30, content, 30));
                Override("SkylineProfileEditorInset", new Thickness(content, 30, content, 0));
            }

            if (_activeOffset == "28")
                Override("SkylineLandingOffset", new Thickness(0, 28, 0, 0));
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
