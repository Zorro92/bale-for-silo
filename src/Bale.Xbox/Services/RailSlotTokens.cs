using Bale.Core.Browse;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox.Services;

/// <summary>
/// Publishes the computed <see cref="RailSlotLayout"/> tokens to Application.Resources in OnLaunched,
/// matching DebugLayoutPreview's pattern: build a fresh merged ResourceDictionary and shadow styles
/// that resolve those tokens inside Skyline.xaml, without touching Source-loaded dictionaries or App().
/// </summary>
internal static class RailSlotTokens
{
    // CalendarDayShelf.swift:144 (24 pt = 12 epx) vertical breathing room for the 1.05 focus lift.
    private const double CalendarVerticalInset = 12;

    internal static void Apply(Func<ResourceDictionary> getResources)
    {
        try
        {
            var resources = getResources();
            var calendar = RailSlotLayout.Calendar;
            var inset = new Thickness(calendar.SideInset, CalendarVerticalInset, calendar.TrailingInset, CalendarVerticalInset);
            // Browse binds each row's dimensions from its preset, with per-cover heights for square art.
            var poster = RailSlotLayout.HomePoster;
            var landscape = RailSlotLayout.HomeLandscape;
            var browseInset = new Thickness(poster.SideInset, HomeRowVirtualization.RailVerticalInset,
                poster.TrailingInset, HomeRowVirtualization.RailVerticalInset);
            var overlay = new ResourceDictionary
            {
                ["SkylineCalendarPosterWidth"] = calendar.CardWidth,
                ["SkylineCalendarPosterHeight"] = calendar.CardHeight,
                ["SkylineCalendarRailInset"] = inset,
                ["SkylineHomePosterWidth"] = poster.CardWidth,
                ["SkylineHomePosterHeight"] = poster.CardHeight,
                ["SkylineHomeLandscapeWidth"] = landscape.CardWidth,
                ["SkylineHomeLandscapeHeight"] = landscape.CardHeight,
                ["SkylineBrowseSlotRailInset"] = browseInset,
            };

            ShadowStyle(resources, overlay, "SkylineCalendarCardRailStyle", typeof(ListView),
                (RailLayout.CardWidthProperty, calendar.CardWidth),
                (RailLayout.CardHeightProperty, calendar.CardHeight),
                (RailLayout.ContentInsetProperty, inset));
            ShadowStyle(resources, overlay, "SkylineCalendarPosterStyle", typeof(Grid),
                (FrameworkElement.WidthProperty, calendar.CardWidth),
                (FrameworkElement.HeightProperty, calendar.CardHeight));

            ShadowStyle(resources, overlay, "SkylineBrowseSlotRailStyle", typeof(ListView),
                (RailLayout.ContentInsetProperty, browseInset));

            resources.MergedDictionaries.Add(overlay);
        }
        catch (Exception ex)
        {
            Log.Error("Rail slot tokens", ex);
        }
    }

    private static void ShadowStyle(
        ResourceDictionary resources,
        ResourceDictionary overlay,
        string styleKey,
        Type targetType,
        params (DependencyProperty Property, object Value)[] setters)
    {
        if (resources[styleKey] is not Style basedOn)
        {
            throw new InvalidOperationException($"Skyline rail style is missing: {styleKey}");
        }

        var style = new Style(targetType) { BasedOn = basedOn };
        foreach (var (property, value) in setters)
        {
            style.Setters.Add(new Setter(property, value));
        }

        overlay.Add(styleKey, style);
    }
}
