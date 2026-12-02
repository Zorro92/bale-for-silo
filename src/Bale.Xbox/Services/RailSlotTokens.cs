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
            var overlay = new ResourceDictionary
            {
                ["SkylineCalendarPosterWidth"] = calendar.CardWidth,
                ["SkylineCalendarPosterHeight"] = calendar.CardHeight,
                ["SkylineCalendarRailInset"] = inset,
            };

            ShadowStyle(resources, overlay, "SkylineCalendarCardRailStyle", typeof(ListView),
                (RailLayout.CardWidthProperty, calendar.CardWidth),
                (RailLayout.CardHeightProperty, calendar.CardHeight),
                (RailLayout.ContentInsetProperty, inset));
            ShadowStyle(resources, overlay, "SkylineCalendarPosterStyle", typeof(Grid),
                (FrameworkElement.WidthProperty, calendar.CardWidth),
                (FrameworkElement.HeightProperty, calendar.CardHeight));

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
