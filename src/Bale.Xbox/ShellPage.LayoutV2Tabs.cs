using System.Runtime.CompilerServices;
using Bale.Core.Auth;
using Bale.Core.Connection;
using Bale.Core.Layout;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.Foundation;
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
    private static readonly Dictionary<string, uint> LaunchAccentMarks = new(StringComparer.Ordinal);
    private readonly ConditionalWeakTable<ToggleButton, TabChrome> _tabChrome = new();
    private readonly UISettings _topBarSettings = new();
    private readonly AccessibilitySettings _topBarAccessibility = new();
    private readonly SolidColorBrush _topBarMark = new();
    private uint _serverAccentMark = LayoutColors.Accent;

    private void ConfigureTopBar()
    {
        var tokens = LayoutV2.Tokens;
        TopBar.Margin = new Thickness(tokens.ContentLeft, tokens.SafeTop,
            tokens.Platform.Width - tokens.ContentRight, 0);
        TopBar.Height = tokens.TopBarHeight;
        AvatarButton.Width = AvatarButton.Height = tokens.TopBarHeight;
        AvatarInitial.FontFamily = LayoutV2.Inter;
        AvatarInitial.FontSize = tokens.Body.Size;
        Wordmark.FontFamily = LayoutV2.Inter;
        Wordmark.FontSize = tokens.Body.Size;
        Wordmark.FontWeight = FontWeights.Bold;
        Wordmark.Foreground = new SolidColorBrush(LayoutV2.FromArgb(LayoutColors.TopBarWordmark));
        // The render uses 2u of tracking. XAML measures this as thousandths of an em.
        Wordmark.CharacterSpacing = (int)Math.Round(1000 * (tokens.GapSmall / 2) / Wordmark.FontSize);
        UiShadow.Attach(WordmarkShadow, Wordmark, new UiShadow.Settings(
            LayoutV2.FromArgb(LayoutColors.TopBarWordmarkShadow), (float)LayoutColors.TopBarWordmarkShadowOpacity,
            (float)tokens.TopBarWordmarkShadowBlur, OffsetY: 0));
        Root.LostFocus += (_, _) => UpdateTopBarFocus();
        Tabs.LayoutUpdated += (_, _) => RepositionTopBarMenu();
    }

    private void CacheTopBarAccent()
    {
        if (Session.Client is { } client)
        {
            string server = ServerAddress.ToBaseUrl(client.Server);
            if (!LaunchAccentMarks.TryGetValue(server, out _serverAccentMark))
            {
                _serverAccentMark = AccentMark.FromServerColor(AppSettings.GetServerBranding(client.Server).AccentColor);
                LaunchAccentMarks.Add(server, _serverAccentMark);
                if (!AppSettings.HasCachedServerAccent(server)) _ = WarmServerAccentAsync(client.Server, server);
            }
        }
        UpdateTopBarAccent();
    }

    // Older saved sessions have never cached this branding field. Prime it for the next launch
    // without holding up Home or changing the colors of the current process.
    private static async Task WarmServerAccentAsync(Uri uri, string server)
    {
        try
        {
            if (await ServerBranding.FetchAsync(uri) is { } branding && !AppSettings.HasCachedServerAccent(server))
                AppSettings.CacheServerAccent(server, branding.AccentColor);
        }
        catch (Exception ex)
        {
            Log.Error("Cache server accent", ex);
        }
    }

    private void UpdateTopBarAccent()
    {
        _topBarMark.Color = _topBarAccessibility.HighContrast
            ? _topBarSettings.UIElementColor(UIElementType.WindowText)
            : LayoutV2.FromArgb(_serverAccentMark);
    }

    private void OnTabPanelLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is StackPanel panel) panel.Spacing = LayoutV2.Tokens.GapSmall;
    }

    private void OnTabLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton { DataContext: TabView item } tab) return;
        if (!_tabChrome.TryGetValue(tab, out var chrome) || !ReferenceEquals(chrome.Item, item))
        {
            _tabChrome.Remove(tab);
            chrome = new TabChrome(tab, item, _topBarMark);
            _tabChrome.Add(tab, chrome);
        }

        var focused = FocusManager.GetFocusedElement() as DependencyObject;
        chrome.Update(ResolveTopBarTab(item, focused), animate: false);
    }

    private TopBarTabState ResolveTopBarTab(TabView item, DependencyObject? focused)
    {
        // TB-7 uses logical menu state. An exiting panel may still be visible during its own fade.
        bool inBar = IsWithin(focused, TopBar);
        bool barFocused = inBar || _libraryMenu.IsOpen || _forYouMenu.IsOpen
            || ProfilePanel.Visibility == Visibility.Visible;
        var focusedTab = inBar && focused is Control { DataContext: TabView view } ? view.Destination : (TopBarTab?)null;
        return TopBarTabState.Resolve(item.Destination, CurrentTab?.Destination, focusedTab, barFocused);
    }

    private void UpdateTopBarFocus()
    {
        UpdateTopBarAccent();
        var focused = FocusManager.GetFocusedElement() as DependencyObject;
        bool animate = _topBarSettings.AnimationsEnabled;
        foreach (var item in _tabs)
        {
            if (ButtonFor(item) is { } tab && _tabChrome.TryGetValue(tab, out var chrome))
                chrome.Update(ResolveTopBarTab(item, focused), animate);
        }
    }

    private sealed class TabChrome
    {
        private readonly LayoutTokens _tokens = LayoutV2.Tokens;
        private readonly ToggleButton _tab;
        private readonly Border _fill;
        private readonly Border _cursor;
        private readonly Border _mark;
        private readonly Viewbox _icon;
        private readonly TextBlock _label;
        private readonly RectangleGeometry _labelClip = new();
        private readonly double _labelWidth;
        private readonly double _labelHeight;
        private TopBarTabState? _state;
        private Storyboard? _fade;
        private Storyboard? _focusMotion;

        public TabView Item { get; }

        public TabChrome(ToggleButton tab, TabView item, Brush mark)
        {
            _tab = tab;
            Item = item;
            tab.Height = _tokens.TopBarHeight;
            var radius = new CornerRadius(_tokens.TabRadius);
            _fill = new Border
            {
                Background = new SolidColorBrush(LayoutV2.FromArgb(LayoutColors.TopBarPill)),
                CornerRadius = radius,
            };
            _cursor = new Border
            {
                BorderBrush = new SolidColorBrush(LayoutV2.FromArgb(LayoutColors.TopBarCursor)),
                BorderThickness = new Thickness(_tokens.TopBarCursor),
                CornerRadius = radius,
            };
            _icon = LucideIcon.Create(IconPath(item.Destination), _tokens.TopBarIconSize);
            double inset = TopBarLayout.IconInset(_tokens);
            Canvas.SetLeft(_icon, inset);
            Canvas.SetTop(_icon, inset);

            _label = new TextBlock
            {
                Text = item.Title,
                FontFamily = LayoutV2.Inter,
                FontSize = _tokens.Body.Size,
                FontWeight = FontWeights.Normal,
                Foreground = new SolidColorBrush(LayoutV2.FromArgb(LayoutColors.TopBarLabel)),
                Clip = _labelClip,
            };
            _label.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            _labelWidth = _label.DesiredSize.Width;
            _labelHeight = _label.DesiredSize.Height;
            Canvas.SetLeft(_label, TopBarLayout.LabelLeft(_tokens));
            Canvas.SetTop(_label, (_tokens.TopBarHeight - _labelHeight) / 2);

            _mark = new Border
            {
                Background = mark,
                Height = _tokens.TopBarMarkHeight,
                CornerRadius = new CornerRadius(_tokens.TopBarMarkHeight / 2),
            };
            var ink = new Canvas { Children = { _icon, _label, _mark } };
            ink.SizeChanged += (_, args) =>
            {
                // Reveal the label with the pill, keeping its full advance for the mark and expansion.
                double available = args.NewSize.Width - TopBarLayout.LabelLeft(_tokens) - _tokens.TopBarLabelEndPadding;
                _labelClip.Rect = new Rect(0, 0, Math.Clamp(available, 0, _labelWidth), _labelHeight);
            };
            tab.Content = new Grid { IsHitTestVisible = false, Children = { _fill, ink, _cursor } };
        }

        public void Update(TopBarTabState state, bool animate)
        {
            _tab.IsChecked = state.Current;
            if (_state == state) return;
            if (_state is not { } previous)
            {
                ApplyOpacity(state);
                ApplyFocus(state);
            }
            else
            {
                if (previous.PillOpacity != state.PillOpacity || previous.IconOpacity != state.IconOpacity)
                    Fade(state, animate);
                if (previous.Expanded != state.Expanded)
                    MoveFocus(state, animate);
            }
            _mark.Visibility = state.Current ? Visibility.Visible : Visibility.Collapsed;
            _state = state;
        }

        private void ApplyOpacity(TopBarTabState state)
        {
            _fill.Opacity = state.PillOpacity;
            _icon.Opacity = state.IconOpacity;
        }

        private void Fade(TopBarTabState state, bool animate)
        {
            var motion = new Storyboard { FillBehavior = FillBehavior.Stop };
            AddMotion(motion, _fill, "Opacity", _fill.Opacity, state.PillOpacity, LayoutTokens.TopBarFadeMilliseconds);
            AddMotion(motion, _icon, "Opacity", _icon.Opacity, state.IconOpacity, LayoutTokens.TopBarFadeMilliseconds);
            _fade?.Stop();
            ApplyOpacity(state);
            _fade = Start(motion, animate);
        }

        private void ApplyFocus(TopBarTabState state)
        {
            _tab.Width = TopBarLayout.Width(_tokens, state.Expanded, _labelWidth);
            _label.Opacity = _cursor.Opacity = state.Expanded ? 1 : 0;
            var mark = TopBarLayout.Mark(_tokens, state.Expanded, _labelWidth);
            Canvas.SetLeft(_mark, mark.X);
            Canvas.SetTop(_mark, mark.Y);
            _mark.Width = mark.Width;
        }

        private void MoveFocus(TopBarTabState state, bool animate)
        {
            // The centered ItemsControl takes the sum of these animated widths, moving both outer
            // edges together. The label's clip tracks the actual canvas width at each layout pass.
            var motion = new Storyboard { FillBehavior = FillBehavior.Stop };
            const int duration = TopBarLayout.FocusMilliseconds;
            var mark = TopBarLayout.Mark(_tokens, state.Expanded, _labelWidth);
            double opacity = state.Expanded ? 1 : 0;
            AddMotion(motion, _tab, "Width", _tab.Width, TopBarLayout.Width(_tokens, state.Expanded, _labelWidth), duration, dependent: true);
            AddMotion(motion, _cursor, "Opacity", _cursor.Opacity, opacity, duration);
            AddMotion(motion, _label, "Opacity", _label.Opacity, opacity, duration);
            AddMotion(motion, _mark, "Width", _mark.Width, mark.Width, duration, dependent: true);
            AddMotion(motion, _mark, "(Canvas.Left)", Canvas.GetLeft(_mark), mark.X, duration, dependent: true);
            AddMotion(motion, _mark, "(Canvas.Top)", Canvas.GetTop(_mark), mark.Y, duration, dependent: true);
            _focusMotion?.Stop();
            ApplyFocus(state);
            _focusMotion = Start(motion, animate);
        }

        private static Storyboard? Start(Storyboard motion, bool animate)
        {
            if (!animate || motion.Children.Count == 0) return null;
            motion.Begin();
            return motion;
        }

        private static void AddMotion(Storyboard motion, DependencyObject target,
            string property, double from, double to, int milliseconds, bool dependent = false)
        {
            if (from == to) return;
            var animation = new DoubleAnimation
            {
                From = from,
                To = to,
                Duration = new Duration(TimeSpan.FromMilliseconds(milliseconds)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut },
                EnableDependentAnimation = dependent,
            };
            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, property);
            motion.Children.Add(animation);
        }

        private static string IconPath(TopBarTab destination) => destination switch
        {
            TopBarTab.Search => LucidePaths.Search,
            TopBarTab.Home => LucidePaths.House,
            TopBarTab.Movies => LucidePaths.Film,
            TopBarTab.Series => LucidePaths.Tv,
            TopBarTab.Music => LucidePaths.Music,
            TopBarTab.Audiobooks => LucidePaths.BookHeadphones,
            TopBarTab.Mixed => LucidePaths.Layers,
            TopBarTab.ForYou => LucidePaths.Sparkles,
            TopBarTab.Calendar => LucidePaths.Calendar,
            _ => throw new ArgumentOutOfRangeException(nameof(destination)),
        };
    }
}
