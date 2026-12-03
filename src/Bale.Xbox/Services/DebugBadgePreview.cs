#if DEBUG_SERVER
using Bale.Core.Layout;
using Bale.Xbox.Views;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Services;

/// <summary>Applies the session preview to realized badge borders without disturbing their cards.</summary>
internal static class DebugBadgePreview
{
    private enum AppliedShape { Current, Pill }

    private static readonly Brush PillBackground = new SolidColorBrush(Color.FromArgb(140, 0, 0, 0));
    private static readonly Brush PillStroke = new SolidColorBrush(Color.FromArgb(64, 255, 255, 255));
    private static readonly FontFamily Inter = new("ms-appx:///Assets/Fonts/InterVariable.ttf#Inter Variable");

    internal static double? Minimum { get; private set; }
    internal static bool Pill { get; private set; }

    internal static void Set(double? minimum, bool pill)
    {
        if (Minimum == minimum && Pill == pill)
            return;

        Minimum = minimum;
        Pill = pill;
        if (Window.Current.Content is { } root)
            RefreshTree(root);
    }

    private static void RefreshTree(DependencyObject root)
    {
        if (root is Border { DataContext: BadgeView } badge)
            Apply(badge);

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
            RefreshTree(VisualTreeHelper.GetChild(root, index));
    }

    internal static bool NeedsApply(Border border) =>
        border.Tag is AppliedShape ||
        ((Minimum.HasValue || Pill) && border.DataContext is BadgeView { PreviewScaledFontSize: not null });

    internal static void Apply(Border border)
    {
        if (border.Child is not TextBlock text || border.DataContext is not BadgeView badge || !NeedsApply(border))
            return;

        var wasPill = border.Tag is AppliedShape.Pill;
        var scaled = badge.PreviewScaledFontSize;
        var usePill = Pill && scaled.HasValue;
        if (usePill && !wasPill)
            border.SizeChanged += UpdatePillRadius;
        else if (!usePill && wasPill)
            border.SizeChanged -= UpdatePillRadius;

        text.FontSize = scaled is { } size ? BadgePreview.FontSize(size, badge.FontSize, Minimum) : badge.FontSize;
        if (usePill)
        {
            border.Tag = AppliedShape.Pill;
            var inline = BadgePreview.PillInlinePadding(text.FontSize);
            var block = BadgePreview.PillBlockPadding(text.FontSize);
            border.Padding = new Thickness(inline, block, inline, block);
            border.BorderThickness = new Thickness(BadgePreview.PillBorderThickness);
            border.BorderBrush = PillStroke;
            border.Background = PillBackground;
            text.FontFamily = Inter;
            border.CornerRadius = new CornerRadius(BadgePreview.PillCornerRadius(border.ActualHeight));
        }
        else
        {
            border.Tag = scaled.HasValue && Minimum.HasValue ? AppliedShape.Current : null;
            border.Padding = badge.Padding;
            border.BorderThickness = badge.Border;
            border.CornerRadius = badge.Radius;
            if (wasPill)
            {
                border.ClearValue(Border.BorderBrushProperty);
                border.ClearValue(Border.BackgroundProperty);
                text.ClearValue(TextBlock.FontFamilyProperty);
            }
        }
    }

    private static void UpdatePillRadius(object sender, SizeChangedEventArgs args)
    {
        if (sender is Border border)
            border.CornerRadius = new CornerRadius(BadgePreview.PillCornerRadius(args.NewSize.Height));
    }
}
#endif
