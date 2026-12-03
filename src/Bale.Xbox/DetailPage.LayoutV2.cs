using Bale.Core.Detail;
using Bale.Xbox.Controls;
using Bale.Xbox.Services;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox;

public sealed partial class DetailPage
{
    private static readonly SolidColorBrush V2ActionFill = new(Color.FromArgb(29, 255, 255, 255));
    private static readonly SolidColorBrush V2PlayText = new(Colors.Black);
    private static readonly SolidColorBrush V2ProgressTrack = new(Color.FromArgb(38, 0, 0, 0));
    private TextBlock? _v2Remaining;
    private Border? _v2Progress;
    private readonly ScaleTransform _v2ProgressFill = new();
    private Button? _v2Trailer;
    private FontIcon? _v2WatchlistIcon;
    private string? _v2Quality;

    private void ConfigureLayoutV2()
    {
        var tokens = LayoutV2.Tokens;
        UseLayoutRounding = false;
        Background = null;
        Wash.Visibility = ArtBox.Visibility = Visibility.Collapsed;
        PageContent.Padding = new Thickness(0, 0, 0, tokens.SafeTop + tokens.GapLarge);
        Hero.Margin = new Thickness(tokens.ContentLeft, tokens.InfoBox.Buttons.Top,
            tokens.Platform.Width - tokens.ContentRight, 0);
        Hero.HorizontalAlignment = HorizontalAlignment.Stretch;
        Hero.Spacing = 0;
        PlaybackBlock.Visibility = Visibility.Collapsed;
        ActionsRow.Margin = new Thickness(0);
        Actions.Height = tokens.InfoBox.Buttons.Height;
        ActionsRow.Children.Remove(ActionStatus);
        ActionStatus.Margin = new Thickness(tokens.ContentLeft, tokens.InfoBox.Buttons.Bottom, tokens.Platform.Width - tokens.ContentRight, 0);
        LayoutV2.TextLine(ActionStatus, tokens.Caption);
        ActionStatus.VerticalAlignment = VerticalAlignment.Top;
        ActionStatus.HorizontalAlignment = HorizontalAlignment.Right;
        ActionStatus.IsHitTestVisible = false;
        Root.Children.Insert(Root.Children.IndexOf(PageScroller) + 1, ActionStatus);
        PageScroller.ViewChanged += (_, _) => UpdateCompactHeroScroll();

        SupportingSections.Margin = LayoutV2.TopGap(tokens.DetailLeadGap);
        SupportingSections.Spacing = 0;
        DetailsSection.Margin = new Thickness(tokens.ContentLeft, 0, tokens.Platform.Width - tokens.ContentRight, 0);
        EpisodesSection.Margin = LayoutV2.TopGap(tokens.DetailLeadGap);
        SeasonBand.Height = tokens.TabHeight;
        EpisodeRailBand.Margin = LayoutV2.TopGap(tokens.SeasonRailGap);
        EpisodeRailBand.Height = tokens.EpisodeRailHeight;
        NoEpisodes.Padding = new Thickness(tokens.ContentLeft, tokens.FocusReach, 0, 0);
        LayoutV2.TextLine(NoEpisodes, tokens.Body);
        NoEpisodes.Height = double.NaN;
        ConfigureV2EpisodeSkeleton();

        CastSection.UseLayoutV2(LayoutV2.Cast, tokens.Cast);
        EpisodesSectionRail.UseLayoutV2(LayoutV2.Wide, tokens.Wide, hasHeading: false);
        TrailersSection.UseLayoutV2(LayoutV2.Wide, tokens.Wide);
        SimilarSection.UseLayoutV2(LayoutV2.Poster, tokens.Poster);
        CollectionsSection.UseLayoutV2(LayoutV2.Poster, tokens.Poster);
        _castRail.SlotLayout = LayoutV2.Cast;
        _episodesRail.SlotLayout = _trailersRail.SlotLayout = LayoutV2.Wide;
        _similarRail.SlotLayout = _collectionsRail.SlotLayout = LayoutV2.Poster;

        ConfigureV2Actions();
    }

    private void ConfigureV2EpisodeSkeleton()
    {
        var tokens = LayoutV2.Tokens;
        var skeleton = new StackPanel
        {
            Margin = new Thickness(tokens.ContentLeft, tokens.FocusReach, 0, 0),
            Orientation = Orientation.Horizontal,
            Spacing = tokens.GapMedium,
        };
        for (var i = 0; i < tokens.Wide.Count; i++)
            skeleton.Children.Add(new Border
            {
                Width = tokens.Wide.Width, Height = tokens.Wide.Height, VerticalAlignment = VerticalAlignment.Top,
                CornerRadius = new CornerRadius(tokens.CardRadius), Background = V2ActionFill,
            });
        EpisodesLoading.Children.Clear();
        EpisodesLoading.Children.Add(skeleton);
    }

    private void ConfigureV2Actions()
    {
        var tokens = LayoutV2.Tokens;
        var playContent = ActionContent("\uF5B0", PlayLabel, V2PlayText);
        _v2Remaining = new TextBlock { Foreground = new SolidColorBrush(Color.FromArgb(255, 85, 85, 85)) };
        LayoutV2.TextLine(_v2Remaining, tokens.Body);
        _v2Remaining.Margin = new Thickness(tokens.GapSmall, 0, 0, 0);
        playContent.Spacing = 0;
        PlayLabel.Margin = _v2Remaining.Margin;
        playContent.Children.Add(_v2Remaining);
        var progressRadius = new CornerRadius(tokens.BadgeGap);
        _v2Progress = new Border
        {
            Height = tokens.ProgressHeight, CornerRadius = progressRadius, Background = V2ProgressTrack,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, tokens.ButtonProgressBottom),
            IsHitTestVisible = false,
            Child = new Border { CornerRadius = progressRadius, Background = V2PlayText, RenderTransform = _v2ProgressFill },
        };
        var play = new Grid();
        play.Children.Add(playContent);
        play.Children.Add(_v2Progress);
        PlayButton.Content = null;
        Configure(PlayButton, play, primary: true);
        Configure(StartOverButton, ActionContent("\uE892", Label("Restart")));
        AutomationProperties.SetName(StartOverButton, "Restart");

        _v2Trailer = new Button { Visibility = Visibility.Collapsed };
        _v2Trailer.Click += OnV2TrailerClick;
        Configure(_v2Trailer, ActionContent("\uE8B2", Label("Trailer")));
        AutomationProperties.SetName(_v2Trailer, "Trailer");
        Actions.Items.Insert(2, _v2Trailer);
        var watchlist = ActionContent("\uE710", Label("Watchlist"));
        _v2WatchlistIcon = (FontIcon)watchlist.Children[0];
        Configure(WatchlistButton, watchlist);
        Configure(MoreButton, ActionContent("\uE712", null));
        MoreButton.Width = tokens.ButtonHeight;

        Actions.Items.Remove(EditionSelector);
        Actions.Items.Remove(VersionSelector);
        Actions.Items.Remove(AudioSelector);
        Actions.Items.Remove(SubtitleSelector);

        void Configure(Button button, UIElement content, bool primary = false)
        {
            button.Height = tokens.ButtonHeight;
            button.Margin = ReferenceEquals(button, PlayButton) ? new Thickness(0) : new Thickness(tokens.ButtonGap, 0, 0, 0);
            button.Width = double.NaN;
            LayoutV2.Button(button, content, tokens.ButtonRadius, primary ? LayoutV2.White : V2ActionFill,
                new Thickness(primary ? tokens.GapMedium : tokens.GapSmall, 0, primary ? tokens.GapMedium : tokens.GapSmall, 0));
        }

        static TextBlock Label(string text) => new() { Text = text };

        StackPanel ActionContent(string glyph, TextBlock? label, Brush? foreground = null)
        {
            var color = foreground ?? LayoutV2.White;
            var panel = new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = tokens.GapSmall,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            panel.Children.Add(new FontIcon { Glyph = glyph, FontSize = tokens.ButtonIconSize, Foreground = color });
            if (label is not null)
            {
                LayoutV2.TextLine(label, tokens.Body);
                label.Foreground = color;
                label.FontWeight = Windows.UI.Text.FontWeights.SemiBold;
                panel.Children.Add(label);
            }
            return panel;
        }
    }

    private void OnActionPanelLoaded(object sender, RoutedEventArgs args)
    {
        if (LayoutV2.Enabled && sender is StackPanel panel) panel.Spacing = 0;
    }

    private void OnSeasonPanelLoaded(object sender, RoutedEventArgs args)
    {
        if (!LayoutV2.Enabled || sender is not StackPanel panel) return;
        var tokens = LayoutV2.Tokens;
        panel.Margin = new Thickness(tokens.ContentLeft, 0, tokens.Platform.Width - tokens.ContentRight, 0);
        panel.Spacing = tokens.GapSmall;
    }

    private static void ConfigureV2SeasonTab(ToggleButton tab, string title)
    {
        var tokens = LayoutV2.Tokens;
        var label = new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center };
        LayoutV2.TextLine(label, tokens.Body);
        tab.Height = tokens.TabHeight;
        var chrome = LayoutV2.Button(tab, label, tokens.PillRadius, V2ActionFill,
            new Thickness(tokens.GapMedium, 0, tokens.GapMedium, 0));
        void Update()
        {
            var selected = tab.IsChecked == true;
            chrome.Background = selected ? LayoutV2.White : V2ActionFill;
            label.Foreground = selected ? V2PlayText : LayoutV2.White;
        }
        tab.Checked += (_, _) => Update();
        tab.Unchecked += (_, _) => Update();
        Update();
    }

    private void ShowV2Play(ItemDetail detail)
    {
        var resume = Core.Detail.PlayLabel.ResumeFor(detail, _playEpisode);
        var duration = detail.PlaysEpisodes ? _playEpisode?.DurationSeconds : detail.DurationSeconds;
        var presentation = LayoutV2Editorial.Resume(resume, duration);
        PlayLabel.Text = detail.PlaysEpisodes ? Core.Detail.PlayLabel.For(detail, _playEpisode)
            : resume is > 0 ? "Resume" : "Play";
        if (_v2Remaining is { } remaining)
        {
            remaining.Text = presentation.Remaining ?? string.Empty;
            remaining.Visibility = presentation.Remaining is null ? Visibility.Collapsed : Visibility.Visible;
        }
        if (_v2Progress is { } progress)
        {
            _v2ProgressFill.ScaleX = presentation.Fraction;
            progress.Visibility = presentation.Fraction > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        if (_v2Trailer is { } trailer)
            trailer.Visibility = HeroTrailer(detail) is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private static TrailerCard? HeroTrailer(ItemDetail detail) =>
        detail.Trailers.FirstOrDefault(card => TrailerLaunch.For(card) is TrailerLink)
        ?? detail.Trailers.FirstOrDefault(card => TrailerLaunch.For(card) is ExtraPlayback);

    private async void OnV2TrailerClick(object sender, RoutedEventArgs args)
    {
        if (_detail is { } detail && HeroTrailer(detail) is { } trailer)
            await PlayTrailerAsync(trailer);
    }

    private void UpdateV2SupportingGaps()
    {
        var first = true;
        foreach (var child in SupportingSections.Children)
        {
            if (child is not FrameworkElement { Visibility: Visibility.Visible } section) continue;
            var inset = ReferenceEquals(section, DetailsSection) ? LayoutV2.Tokens.ContentLeft : 0;
            section.Margin = new Thickness(inset, first ? 0 : LayoutV2.Tokens.GapMedium, inset, 0);
            first = false;
        }
        SupportingSections.Margin = LayoutV2.TopGap(EpisodesSection.Visibility == Visibility.Visible
            ? LayoutV2.Tokens.GapMedium : LayoutV2.Tokens.DetailLeadGap);
    }

    private DetailMoreAction[] V2PlaybackActions()
    {
        if (!LayoutV2.Enabled || PlaybackDetail is not { } detail) return [];
        var selection = _playbackSelections.For(detail);
        return Enum.GetValues<PlaybackSelectorKind>()
            .Where(kind => PlaybackFormatting.SelectorIsInteractive(kind, detail, selection))
            .Select(kind => kind switch
            {
                PlaybackSelectorKind.Version => DetailMoreAction.Quality,
                PlaybackSelectorKind.Audio => DetailMoreAction.Audio,
                PlaybackSelectorKind.Subtitles => DetailMoreAction.Subtitles,
                _ => DetailMoreAction.Edition,
            }).ToArray();
    }
}
