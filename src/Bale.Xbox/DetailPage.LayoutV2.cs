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
    private TextBlock? _v2PlayLabel;
    private TextBlock? _v2Remaining;
    private StackPanel? _v2PlayContent;
    private Border? _v2Progress;
    private readonly ScaleTransform _v2ProgressFill = new();
    private Button? _v2Trailer;
    private FontIcon? _v2WatchlistIcon;

    private bool TryConfigureLayoutV2()
    {
        var setup = new LayoutV2Setup();
        try
        {
            ConfigureLayoutV2(setup);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error("Detail layout v2, restoring v1", ex);
            setup.RollBack();
            _v2PlayLabel = _v2Remaining = null;
            _v2PlayContent = null;
            _v2Progress = null;
            _v2Trailer = null;
            _v2WatchlistIcon = null;
            return false;
        }
    }

    private void ConfigureLayoutV2(LayoutV2Setup setup)
    {
        var tokens = LayoutV2.Tokens;
        ConfigureV2Actions(setup);
        setup.Remember(this, UseLayoutRoundingProperty, BackgroundProperty);
        setup.Remember(Wash, VisibilityProperty);
        setup.Remember(ArtBox, VisibilityProperty);
        setup.Remember(PageContent, StackPanel.PaddingProperty);
        setup.Remember(Hero, MarginProperty, HorizontalAlignmentProperty, StackPanel.SpacingProperty);
        setup.Remember(PlaybackBlock, VisibilityProperty);
        setup.Remember(ActionsRow, MarginProperty);
        setup.Remember(Actions, HeightProperty);
        setup.Remember(ActionStatus, MarginProperty, VerticalAlignmentProperty, HorizontalAlignmentProperty, IsHitTestVisibleProperty);
        setup.Remember(SupportingSections, MarginProperty, StackPanel.SpacingProperty);
        setup.Remember(DetailsSection, MarginProperty);
        setup.Remember(EpisodesSection, MarginProperty, MinHeightProperty);
        setup.Remember(SeasonBand, HeightProperty);
        setup.Remember(EpisodeRailBand, MarginProperty, HeightProperty);
        setup.Remember(NoEpisodes, TextBlock.PaddingProperty);

        var statusIndex = ActionsRow.Children.IndexOf(ActionStatus);
        setup.OnRollback(() =>
        {
            if (Root.Children.Contains(ActionStatus)) Root.Children.Remove(ActionStatus);
            if (!ActionsRow.Children.Contains(ActionStatus)) ActionsRow.Children.Insert(statusIndex, ActionStatus);
        });
        var loadingChildren = EpisodesLoading.Children.ToArray();
        setup.OnRollback(() =>
        {
            EpisodesLoading.Children.Clear();
            foreach (var child in loadingChildren) EpisodesLoading.Children.Add(child);
        });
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
        // The row reserves Resume's band: UWP clips a child taller than its slot (0.2.905 console check), so a 48 epx Resume
        // needs a 48 epx row. ActionsRow and Hero take the row's height, so no ancestor is smaller than the button.
        Actions.Height = tokens.ActionBoxHeight;
        ActionsRow.Children.Remove(ActionStatus);
        ActionStatus.Margin = new Thickness(tokens.ContentLeft, tokens.InfoBox.Buttons.Bottom, tokens.Platform.Width - tokens.ContentRight, 0);
        LayoutV2.TextLine(ActionStatus, tokens.Caption, setup);
        ActionStatus.VerticalAlignment = VerticalAlignment.Top;
        ActionStatus.HorizontalAlignment = HorizontalAlignment.Right;
        ActionStatus.IsHitTestVisible = false;
        Root.Children.Insert(Root.Children.IndexOf(PageScroller) + 1, ActionStatus);

        SupportingSections.Margin = LayoutV2.TopGap(tokens.DetailLeadGapBelowActions);
        SupportingSections.Spacing = 0;
        DetailsSection.Margin = new Thickness(tokens.ContentLeft, 0, tokens.Platform.Width - tokens.ContentRight, 0);
        EpisodesSection.Margin = LayoutV2.TopGap(tokens.DetailLeadGapBelowActions);
        EpisodesSection.MinHeight = tokens.PinnedRowMinimumHeight;
        SeasonBand.Height = tokens.TabHeight;
        EpisodeRailBand.Margin = LayoutV2.TopGap(tokens.SeasonRailGap);
        EpisodeRailBand.Height = tokens.EpisodeRailHeight;
        NoEpisodes.Padding = new Thickness(tokens.ContentLeft, tokens.FocusReach, 0, 0);
        LayoutV2.TextLine(NoEpisodes, tokens.Body, setup);
        NoEpisodes.Height = double.NaN;
        ConfigureV2EpisodeSkeleton();

        CastSection.UseLayoutV2(LayoutV2.Cast, tokens.Cast, setup: setup);
        EpisodesSectionRail.UseLayoutV2(LayoutV2.Wide, tokens.Wide, hasHeading: false, setup: setup);
        TrailersSection.UseLayoutV2(LayoutV2.Wide, tokens.Wide, setup: setup);
        SimilarSection.UseLayoutV2(LayoutV2.Poster, tokens.Poster, setup: setup);
        CollectionsSection.UseLayoutV2(LayoutV2.Poster, tokens.Poster, setup: setup);
        SetSlots(_castRail, LayoutV2.Cast);
        SetSlots(_episodesRail, LayoutV2.Wide);
        SetSlots(_trailersRail, LayoutV2.Wide);
        SetSlots(_similarRail, LayoutV2.Poster);
        SetSlots(_collectionsRail, LayoutV2.Poster);

        PageScroller.ViewChanged += (_, _) => UpdateCompactHeroScroll();

        void SetSlots(Rail rail, Core.Browse.RailSlotLayout slots)
        {
            var original = rail.SlotLayout;
            setup.OnRollback(() => rail.SlotLayout = original);
            rail.SlotLayout = slots;
        }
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

    private void ConfigureV2Actions(LayoutV2Setup setup)
    {
        var tokens = LayoutV2.Tokens;
        var template = V2ButtonTemplateSource.Template
            ?? throw new InvalidOperationException("Detail layout v2 button template is missing");
        _v2PlayLabel = Label(PlayLabel.Text);
        var playContent = _v2PlayContent = ActionContent("\uF5B0", _v2PlayLabel, V2PlayText);
        _v2Remaining = new TextBlock { Foreground = new SolidColorBrush(Color.FromArgb(255, 85, 85, 85)) };
        LayoutV2.CenterButtonLabel(_v2Remaining);
        _v2Remaining.Margin = new Thickness(tokens.GapSmall, 0, 0, tokens.ButtonLabelMarginBottom);
        playContent.Spacing = 0;
        _v2PlayLabel.Margin = _v2Remaining.Margin;
        playContent.Children.Add(_v2Remaining);
        // The bar sits at the top of the band under the 40 epx icon/label row, inset by ButtonProgressInset from the
        // button's content edge; the gap below it is the rest of the band (ui-spec §2.2).
        var progressRadius = new CornerRadius(tokens.BadgeGap);
        _v2Progress = new Border
        {
            Height = tokens.ProgressHeight, CornerRadius = progressRadius, Background = V2ProgressTrack,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(tokens.ButtonProgressInset, tokens.ButtonHeight, tokens.ButtonProgressInset, 0),
            IsHitTestVisible = false,
            Child = new Border { CornerRadius = progressRadius, Background = V2PlayText, RenderTransform = _v2ProgressFill },
        };
        var play = new Grid();
        play.Children.Add(playContent);
        play.Children.Add(_v2Progress);
        Configure(PlayButton, play, primary: true);
        Configure(StartOverButton, ActionContent("\uE892", Label("Restart")));
        setup.Remember(StartOverButton, AutomationProperties.NameProperty);
        AutomationProperties.SetName(StartOverButton, "Restart");

        _v2Trailer = new Button { Visibility = Visibility.Collapsed };
        _v2Trailer.Click += OnV2TrailerClick;
        Configure(_v2Trailer, ActionContent("\uE8B2", Label("Trailer")));
        AutomationProperties.SetName(_v2Trailer, "Trailer");
        var trailer = _v2Trailer;
        setup.OnRollback(() => Actions.Items.Remove(trailer));
        Actions.Items.Insert(2, trailer);
        var watchlist = ActionContent("\uE710", Label("Watchlist"));
        _v2WatchlistIcon = (FontIcon)watchlist.Children[0];
        Configure(WatchlistButton, watchlist);
        Configure(MoreButton, ActionContent("\uE712", null));
        MoreButton.Width = tokens.ButtonHeight;

        foreach (var selector in new[] { EditionSelector, VersionSelector, AudioSelector, SubtitleSelector })
        {
            var index = Actions.Items.IndexOf(selector);
            setup.OnRollback(() =>
            {
                if (!Actions.Items.Contains(selector)) Actions.Items.Insert(index, selector);
            });
            Actions.Items.RemoveAt(index);
        }

        void Configure(Button button, UIElement content, bool primary = false)
        {
            setup.Remember(button, HeightProperty, MarginProperty, WidthProperty, VerticalAlignmentProperty);
            button.Height = tokens.ButtonHeight;
            button.Margin = ReferenceEquals(button, PlayButton) ? new Thickness(0) : new Thickness(tokens.ButtonGap, 0, 0, 0);
            button.Width = double.NaN;
            // Every action starts on one line; Resume's band hangs below its 40 epx row (ui-spec §B.1).
            button.VerticalAlignment = VerticalAlignment.Top;
            var inset = primary ? tokens.GapMedium : tokens.GapSmall;
            LayoutV2.Button(button, template, content, tokens.ButtonRadius, primary ? LayoutV2.White : V2ActionFill,
                new Thickness(inset, 0, inset, 0), setup);
        }

        static TextBlock Label(string text) => new() { Text = text };

        StackPanel ActionContent(string glyph, TextBlock? label, Brush? foreground = null) =>
            LayoutV2.IconButtonContent(glyph, label, foreground ?? LayoutV2.White);
    }

    private void OnActionPanelLoaded(object sender, RoutedEventArgs args)
    {
        if (UsesLayoutV2 && sender is StackPanel panel) panel.Spacing = 0;
    }

    private void OnSeasonPanelLoaded(object sender, RoutedEventArgs args)
    {
        if (!UsesLayoutV2 || sender is not StackPanel panel) return;
        var tokens = LayoutV2.Tokens;
        panel.Margin = new Thickness(tokens.ContentLeft, 0, tokens.Platform.Width - tokens.ContentRight, 0);
        panel.Spacing = tokens.GapSmall;
    }

    private void ConfigureV2SeasonTab(ToggleButton tab, string title)
    {
        var tokens = LayoutV2.Tokens;
        var label = new TextBlock { Text = title, FontFamily = LayoutV2.Inter, VerticalAlignment = VerticalAlignment.Center };
        LayoutV2.TextLine(label, tokens.Body);
        tab.Height = tokens.TabHeight;
        var chrome = LayoutV2.Button(tab, V2ButtonTemplateSource.Template, label, tokens.PillRadius, V2ActionFill,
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
        _v2PlayLabel!.Text = detail.PlaysEpisodes ? Core.Detail.PlayLabel.For(detail, _playEpisode)
            : resume is > 0 ? "Resume" : "Play";
        if (_v2Remaining is { } remaining)
        {
            remaining.Text = presentation.Remaining ?? string.Empty;
            remaining.Visibility = presentation.Remaining is null ? Visibility.Collapsed : Visibility.Visible;
        }
        if (_v2Progress is { } progress && _v2PlayContent is { } playContent)
        {
            var showProgress = presentation.Fraction > 0;
            _v2ProgressFill.ScaleX = presentation.Fraction;
            progress.Visibility = showProgress ? Visibility.Visible : Visibility.Collapsed;
            // The button grows downward by the bar band and its top stays level with the other buttons. The content
            // leaves that band free, so its centre line stays at the height of the other buttons' centre.
            var band = showProgress ? LayoutV2.Tokens.ButtonProgressBandHeight : 0;
            PlayButton.Height = LayoutV2.Tokens.ButtonHeight + band;
            playContent.Margin = new Thickness(0, 0, 0, band);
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
        var tokens = LayoutV2.Tokens;
        var episodesFirst = _detail?.PlaysEpisodes == true;
        var first = true;
        foreach (var child in SupportingSections.Children)
        {
            if (child is not FrameworkElement section) continue;
            var visible = section.Visibility == Visibility.Visible;
            if (section is MediaRail rail)
                rail.MinHeight = visible && first && !episodesFirst ? tokens.PinnedRowMinimumHeight : 0;
            if (!visible) continue;
            var inset = ReferenceEquals(section, DetailsSection) ? tokens.ContentLeft : 0;
            section.Margin = new Thickness(inset, first ? 0 : tokens.GapMedium, inset, 0);
            first = false;
        }
        SupportingSections.Margin = LayoutV2.TopGap(episodesFirst ? tokens.GapMedium : tokens.DetailLeadGapBelowActions);
    }

    private DetailMoreAction[] V2PlaybackActions()
    {
        if (!UsesLayoutV2 || PlaybackDetail is not { } detail) return [];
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
