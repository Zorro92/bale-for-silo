using System;
using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox;

/// <summary>
/// Layout v2 top-bar tabs: the pill is the tab height from LayoutTokens (the bar is that tall, and UWP clips a taller
/// child), its radius exactly half of it, and the Inter label sits on its optical centre (ui-spec §B.1). Layout v1
/// keeps SkylineTabStyle untouched.
/// </summary>
public sealed partial class ShellPage
{
    private static readonly string[] TabPillNames = ["SelectedFill", "FocusFill"];
    private static readonly string[] TabLabelNames = ["Content", "FocusedContent"];

    private void OnTabLoaded(object sender, RoutedEventArgs e)
    {
        if (!LayoutV2.Enabled || sender is not ToggleButton tab) return;
        var tokens = LayoutV2.Tokens;
        tab.Height = tokens.TabHeight;
        tab.FontFamily = LayoutV2.Inter;
        tab.FontSize = tokens.Body.Size;
        tab.ApplyTemplate();
        if (VisualTreeHelper.GetChildrenCount(tab) == 0 || VisualTreeHelper.GetChild(tab, 0) is not Grid root) return;
        foreach (var child in root.Children)
        {
            if (child is Border pill && Array.IndexOf(TabPillNames, pill.Name) >= 0)
            {
                pill.CornerRadius = new CornerRadius(tokens.TabRadius);
            }
            else if (child is ContentPresenter label && Array.IndexOf(TabLabelNames, label.Name) >= 0)
            {
                // Same lift on both presenters, so the label doesn't jump when focus arrives.
                label.Margin = new Thickness(0, 0, 0, tokens.ButtonLabelMarginBottom);
            }
        }
    }
}
