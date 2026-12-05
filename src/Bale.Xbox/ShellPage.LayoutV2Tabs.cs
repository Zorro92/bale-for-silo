using System.Runtime.CompilerServices;
using Bale.Core.Layout;
using Bale.Xbox.Services;
using Windows.UI.Text;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;

namespace Bale.Xbox;

public sealed partial class ShellPage
{
    private readonly ConditionalWeakTable<ToggleButton, TabChrome> _tabChrome = new();
    private bool _topBarFocused;

    private void ConfigureTopBarWordmark()
    {
        var tokens = LayoutV2.Tokens;
        Wordmark.FontFamily = LayoutV2.Inter;
        Wordmark.FontSize = tokens.Body.Size;
        Wordmark.FontWeight = FontWeights.Bold;
        Wordmark.Foreground = new SolidColorBrush(LayoutV2.FromArgb(LayoutColors.TopBarWordmark));
        // The render uses 2u of tracking. XAML measures this as thousandths of an em.
        Wordmark.CharacterSpacing = (int)Math.Round(1000 * (tokens.GapSmall / 2) / Wordmark.FontSize);
        UiShadow.Attach(WordmarkShadow, Wordmark, new UiShadow.Settings(
            LayoutV2.FromArgb(LayoutColors.TopBarWordmarkShadow), (float)LayoutColors.TopBarWordmarkShadowOpacity,
            (float)tokens.TopBarWordmarkShadowBlur, OffsetY: 0));
    }

    private void OnTabPanelLoaded(object sender, RoutedEventArgs e)
    {
        if (LayoutV2.Enabled && sender is StackPanel panel) panel.Spacing = LayoutV2.Tokens.GapSmall;
    }

    private void OnTabLoaded(object sender, RoutedEventArgs e)
    {
        if (!LayoutV2.Enabled || sender is not ToggleButton { DataContext: Views.TabView item } tab) return;
        if (_tabChrome.TryGetValue(tab, out _))
        {
            UpdateTopBarTab(tab, animate: false);
            return;
        }
        var tokens = LayoutV2.Tokens;
        tab.Height = tokens.TabHeight;
        tab.CornerRadius = new CornerRadius(tokens.TabRadius);
        // The B.4 side inset and body text size both use 6u.
        tab.Padding = new Thickness(tokens.Body.Size, 0, tokens.Body.Size, 0);
        tab.FontFamily = LayoutV2.Inter;
        tab.FontSize = tokens.Body.Size;
        tab.FontWeight = FontWeights.Normal;
        tab.Background = new SolidColorBrush(LayoutV2.FromArgb(LayoutColors.TopBarPill));
        tab.Foreground = new SolidColorBrush(LayoutV2.FromArgb(LayoutColors.TopBarLabel));
        tab.BorderBrush = new SolidColorBrush(LayoutV2.FromArgb(LayoutColors.TopBarCursor));
        tab.BorderThickness = new Thickness(tokens.TopBarCursor);
        tab.Template = V2TabTemplateSource.Template;
        tab.IsChecked = !_searchSelected && item == _selected;
        tab.ApplyTemplate();
        if (TryAttachTabChrome(tab)) UpdateTopBarTab(tab, animate: false);
    }

    // Finds the template's Pill and Label by name. Under Native AOT template parts can project as plain
    // FrameworkElement (Border, ContentPresenter, Grid alike), so no type tests; a tab whose template isn't
    // built yet is attached on its next update instead.
    private bool TryAttachTabChrome(ToggleButton tab)
    {
        if (_tabChrome.TryGetValue(tab, out _)) return true;
        if (VisualTreeHelper.GetChildrenCount(tab) == 0) return false;
        var root = VisualTreeHelper.GetChild(tab, 0);
        FrameworkElement? fill = null, label = null;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            if (VisualTreeHelper.GetChild(root, i) is not FrameworkElement part) continue;
            if (part.Name == "Pill") fill = part;
            else if (part.Name == "Label") label = part;
        }
        if (fill is null || label is null) return false;
        label.Margin = new Thickness(0, 0, 0, LayoutV2.Tokens.ButtonLabelMarginBottom);
        _tabChrome.Add(tab, new TabChrome(fill, label));
        return true;
    }

    private void UpdateTopBarFocus()
    {
        if (!LayoutV2.Enabled) return;
        // TB-7 uses logical menu state. An exiting panel may still be visible during its own fade.
        var focused = IsWithin(FocusManager.GetFocusedElement() as DependencyObject, TopBar)
            || _libraryMenu.IsOpen || _forYouMenu.IsOpen || ProfilePanel.Visibility == Visibility.Visible;
        if (focused == _topBarFocused) return;
        _topBarFocused = focused;
        var animate = new UISettings().AnimationsEnabled;
        foreach (var item in _tabs)
            if (ButtonFor(item) is { } tab) UpdateTopBarTab(tab, animate);
    }

    private void UpdateTopBarTab(ToggleButton tab, bool animate)
    {
        if (!TryAttachTabChrome(tab) || !_tabChrome.TryGetValue(tab, out var chrome)) return;
        var current = tab.IsChecked == true;
        var fill = current
            ? (_topBarFocused ? LayoutColors.TopBarCurrentPillFocusedOpacity : LayoutColors.TopBarCurrentPillRestOpacity)
            : (_topBarFocused ? LayoutColors.TopBarPillFocusedOpacity : LayoutColors.TopBarPillRestOpacity);
        var label = current ? 1
            : (_topBarFocused ? LayoutColors.TopBarOtherLabelFocusedOpacity : LayoutColors.TopBarOtherLabelRestOpacity);
        chrome.SetOpacity(fill, label, animate);
    }

    private sealed class TabChrome(FrameworkElement fill, FrameworkElement label)
    {
        private Storyboard? _fade;
        private double _fillOpacity = double.NaN;
        private double _labelOpacity = double.NaN;

        internal void SetOpacity(double fillOpacity, double labelOpacity, bool animate)
        {
            if (fillOpacity == _fillOpacity && labelOpacity == _labelOpacity) return;
            _fillOpacity = fillOpacity;
            _labelOpacity = labelOpacity;
            var oldFill = fill.Opacity;
            var oldLabel = label.Opacity;
            _fade?.Stop();
            _fade = null;
            fill.Opacity = fillOpacity;
            label.Opacity = labelOpacity;
            if (!animate) return;
            _fade = new Storyboard { FillBehavior = FillBehavior.Stop };
            AddFade(_fade, fill, oldFill, fillOpacity);
            AddFade(_fade, label, oldLabel, labelOpacity);
            if (_fade.Children.Count > 0) _fade.Begin();
        }

        private static void AddFade(Storyboard storyboard, UIElement element, double from, double to)
        {
            if (from == to) return;
            var animation = new DoubleAnimation
            {
                From = from,
                To = to,
                Duration = new Duration(TimeSpan.FromMilliseconds(LayoutTokens.TopBarFadeMilliseconds)),
            };
            Storyboard.SetTarget(animation, element);
            Storyboard.SetTargetProperty(animation, nameof(UIElement.Opacity));
            storyboard.Children.Add(animation);
        }
    }
}
