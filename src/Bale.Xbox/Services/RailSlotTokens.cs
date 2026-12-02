using Bale.Core.Browse;
using Bale.Core.Detail;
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
            // Every MediaGrid preset has the same side insets. Keep each page's vertical rhythm.
            var grid = MediaGridSpec.Posters.Frame;
            Thickness GridPadding(double top, double bottom) => new(grid.SideInset, top, grid.TrailingInset, bottom);
            var collectionsInset = GridPadding(125, 40);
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
                ["SkylinePersonPagePadding"] = GridPadding(24, 36),
                ["SkylineLibraryBrowseGridPadding"] = GridPadding(108, 40),
                ["SkylineLibraryCollectionsInset"] = collectionsInset,
                ["SkylinePersonalInlineGridPadding"] = GridPadding(12, 24),
                ["SkylinePersonalGridPadding"] = GridPadding(11, 40),
                ["SkylineCatalogPagePadding"] = GridPadding(30, 40),
                ["SkylineSearchResultsPadding"] = GridPadding(2, 40),
                ["SkylineSearchPeopleSectionMargin"] = new Thickness(-grid.SideInset, 12, -grid.TrailingInset, 0),
                ["SkylineLibraryAlphabetCollapsedWidth"] = MediaGridLayout.AlphabetCollapsedWidth,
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

            ShadowStyle(resources, overlay, "SkylineCollectionsScrollerStyle", typeof(ScrollViewer),
                (Control.PaddingProperty, collectionsInset));

            resources.MergedDictionaries.Add(overlay);
        }
        catch (Exception ex)
        {
            Log.Error("Slot layout tokens", ex);
        }
    }

#if DEBUG_SERVER
    internal static void AddDetailPreview(ResourceDictionary resources, ResourceDictionary preview, bool textFloor)
    {
        var poster = RailSlotLayout.HomePoster;
        var landscape = RailSlotLayout.HomeLandscape;
        const double vertical = DetailFirstScreenLayout.RailVerticalInset;
        void SlotStyle(string key, RailSlotLayout layout, double artHeight) =>
            ShadowStyle(resources, preview, key, typeof(ListView),
                (RailLayout.CardWidthProperty, layout.CardWidth),
                (RailLayout.CardHeightProperty, artHeight),
                (RailLayout.ContentInsetProperty, new Thickness(layout.SideInset, vertical, layout.TrailingInset, vertical)),
                (ItemsControl.ItemContainerStyleProperty, resources["SkylineCardItemStyle"]));

        SlotStyle("SkylineDetailCastRailStyle", poster, poster.CardWidth);
        SlotStyle("SkylineDetailEpisodeRailStyle", landscape, landscape.CardHeight);
        SlotStyle("SkylineDetailExtraRailStyle", landscape, landscape.CardHeight);
        SlotStyle("SkylineDetailRelatedRailStyle", poster, poster.CardHeight);
        // Caption height: 7 epx above the title, 3 epx between lines, then 12 + 11 epx
        // of D10 text or 18 + 15 epx when the text floor preview is also active.
        const double captionGaps = 7 + 3;
        preview["SkylineDetailEpisodeRailHeight"] = landscape.CardHeight + 2 * vertical + captionGaps
            + (textFloor ? 18 + 15 : 12 + 11);

        ShadowStyle(resources, preview, "SkylineDetailEpisodeCardStyle", typeof(StackPanel),
            (FrameworkElement.WidthProperty, landscape.CardWidth));
        ShadowStyle(resources, preview, "SkylineDetailEpisodeSkeletonStillStyle", typeof(Border),
            (FrameworkElement.WidthProperty, landscape.CardWidth),
            (FrameworkElement.HeightProperty, landscape.CardHeight));
        ShadowStyle(resources, preview, "SkylineDetailEpisodeSkeletonRailStyle", typeof(StackPanel),
            (StackPanel.SpacingProperty, landscape.Gap),
            (StackPanel.PaddingProperty, new Thickness(landscape.SideInset, vertical, landscape.TrailingInset, vertical)));
        ShadowStyle(resources, preview, "SkylineDetailNoEpisodesStyle", typeof(TextBlock),
            (TextBlock.PaddingProperty, new Thickness(landscape.SideInset, 8, landscape.SideInset, 8)));
        ShadowStyle(resources, preview, "SkylineDetailCastCardNameStyle", typeof(TextBlock),
            (FrameworkElement.HeightProperty, 15.5d),
            (TextBlock.MaxLinesProperty, 1),
            (TextBlock.TextWrappingProperty, TextWrapping.NoWrap));
    }
#endif

    private static void ShadowStyle(
        ResourceDictionary resources,
        ResourceDictionary overlay,
        string styleKey,
        Type targetType,
        params (DependencyProperty Property, object Value)[] setters)
    {
        if (resources[styleKey] is not Style basedOn)
        {
            throw new InvalidOperationException($"Skyline slot style is missing: {styleKey}");
        }

        var style = new Style(targetType) { BasedOn = basedOn };
        foreach (var (property, value) in setters)
        {
            style.Setters.Add(new Setter(property, value));
        }

        overlay[styleKey] = style;
    }
}
