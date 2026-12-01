using System.Numerics;
using Bale.Core.Detail;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Microsoft.Kiota.Abstractions;
using Windows.System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace Bale.Xbox;

/// <summary>A title's detail page (TvItemDetailScreen). Opened with the content id as the navigation parameter.</summary>
public sealed partial class DetailPage : Page, IBackHandler, IRestoresFocus, IPlaybackMenuTree
{
#if DEBUG_SERVER
    internal string DebugRoute => $"content={_contentId}";
#endif

    private const double LogoHeight = 80;

    /// <summary>TvDetailHero's 0.42 sampled-tint strength over black.</summary>
    private const double TintStrength = 0.42;

    /// <summary>Where a body section's top lands when focus enters it (DetailSectionAnchorFraction).</summary>
    private const double SectionAnchor = 0.18;

    private readonly Rail _seasonsRail;
    private readonly Rail _episodesRail;
    private readonly Rail _castRail;
    private readonly CardMenuHost _cardMenu;
    private string _contentId = string.Empty;
    private ItemDetail? _detail;
    private EpisodeCard? _playEpisode;
    private readonly PlaybackSummaryState _playbackSummary = new();
    private string? _nextUpPlaybackTargetId;
    private ItemDetail? _nextUpPlaybackDetail;
    private bool _nextUpPlaybackLoading;
    private int _playbackLoadVersion;
    private SeriesDetailEntry? _routeEntry;
    private string _synopsisOverview = string.Empty;
    private string? _synopsisTagline;
    private string _synopsisTitle = string.Empty;
    private Control? _lastFocused;
    private int _episodeLoadVersion;
    private MaskedArt? _art;
    private List<SeasonView> _tabs = new();
    private SeasonView? _selectedTab;
    // TvItemDetailScreen.kt's isShowingSeriesOverview: a series page's hero shows the series until an
    // entry season/episode, a season pick or episode focus; More > Show Series Info returns to it.
    private bool _seriesOverview = true;
    // TvItemDetailViewModel.kt's loadedSeason: belongs to the mounted rail, not the pending tab.
    private long? _shownSeason;
    private bool _seasonsLoading;
    private bool _episodesLoading;
    private bool _busy;

    /// <summary>Set while the rail swaps seasons: focus briefly falls elsewhere and must not move the page.</summary>
    private bool _swapping;

    public DetailPage()
    {
        _pageCancellation = _pageWork.Token;
        InitializeComponent();
        PlaybackMenus.Register(this);
        _cardMenu = new CardMenuHost(this, PageScroller, item =>
        {
            if (item is EpisodeView episode) _ = PlayEpisodeAsync(episode);
            else if (IsCollectionsItem(item)) OpenCollectionsItem(item);
            else OpenSimilar(item);
        });
        _cardMenu.Changed += OnMenuCardChanged;
        // Listen on the page-owned Image, not the bitmap in Artwork's shared logo cache.
        TitleLogo.ImageOpened += OnLogoOpened;
        TitleLogo.ImageFailed += OnLogoFailed;
        _logoGrace.Tick += OnLogoGrace;
        Loaded += OnDetailLoaded;
        Unloaded += OnDetailUnloaded;

        // Show / Season tabs reveal the focused tab without pinning; entering lands on the selected one.
        _seasonsRail = Rail.Attach(Seasons);
        _seasonsRail.Pin = false;
        _seasonsRail.Center = true;
        _seasonsRail.EntryItem = () => _selectedTab;
        _seasonsRail.Entered += () => ScrollTo(0);

        _episodesRail = Rail.Attach(Episodes);
        _episodesRail.Entered += () => ScrollTo(0);
        _episodesRail.ItemFocused += (_, item) => OnEpisodeFocused(item as EpisodeView);
        _episodesRail.EdgeReached += step => _ = StepSeasonAsync(step);

        _castRail = Rail.Attach(Cast);
        _castRail.Entered += () =>
        {
            if (!_swapping)
            {
                AnchorSection(CastSection);
            }
        };

        _trailersRail = Rail.Attach(Trailers);
        _trailersRail.Entered += () => AnchorSection(TrailersSection);
        _similarRail = Rail.Attach(Similar);
        _similarRail.Entered += () => AnchorSection(SimilarSection);
        CollectionPreview.ItemsSource = _collectionTiles;
        _collectionPreviewRail = Rail.Attach(CollectionPreview);
        _collectionPreviewRail.Entered += () => AnchorSection(CollectionsSection);
        _collectionCardsRail = Rail.Attach(CollectionCards);
        _collectionCardsRail.Entered += () => AnchorSection(CollectionsSection);
        // The section joins the page only once it has a row (PlaceCollectionsSection).
        SupportingSections.Children.Remove(CollectionsSection);

        ActionButton.Attach(StartOverButton);
        ActionButton.Attach(EditionSelector);
        ActionButton.Attach(VersionSelector);
        ActionButton.Attach(AudioSelector);
        ActionButton.Attach(SubtitleSelector);
        ActionButton.Attach(WatchlistButton);
        ActionButton.Attach(MoreButton);
        SelectorMenu.Chosen += OnPlaybackOptionChosen;
        SelectorMenu.Dismissed += CloseSelectorMenu;

        // Row entry lands on the remembered hero action, else Play (Apple 067e6cee). Menu dismiss and player
        // return supply an explicit entry target without fighting Rail's focus boundary.
        _actionsRail = Rail.Attach(Actions);
        _actionsRail.Pin = false;
        _actionsRail.EntryItem = () => _actionEntryTarget ?? HeroEntry();
        Actions.GotFocus += (_, args) =>
        {
            if (HeroActionOf(args.OriginalSource) is { } action) _heroAction = action;
            ScrollTo(0);
            if (_detail is { } detail && ShowingSeriesOverview)
            {
                ShowEditorial(detail, null);
            }
        };

        SynopsisButton.XYFocusDown = PlayButton;
        SynopsisButton.GotFocus += (_, _) => ScrollTo(0);
        PageContent.GotFocus += (_, args) => _lastFocused = args.OriginalSource as Control ?? _lastFocused;

        // The page moves only by the anchors above, never by a focused element's own bring-into-view.
        PageContent.BringIntoViewRequested += (_, args) => args.Handled = true;
        PageScroller.PreviewKeyDown += OnPagePreviewKeyDown;
        PreviewKeyDown += OnDialogPreviewKeyDown;
    }

    /// <summary>
    /// Keyboard Up/Down move focus like the d-pad. The page and season ScrollViewers would otherwise
    /// take the arrows to scroll, so focus lagged behind or stuck. Gamepad keys already go to the focus engine.
    /// </summary>
    private void OnPagePreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        try
        {
            var right = e.Key is VirtualKey.Right or VirtualKey.GamepadDPadRight or VirtualKey.GamepadLeftThumbstickRight;
            var left = e.Key is VirtualKey.Left or VirtualKey.GamepadDPadLeft or VirtualKey.GamepadLeftThumbstickLeft;
            if (right || left)
            {
                // Any deliberate direction revokes a pending exact-card restore (TvSimilarFocusRestoration.kt).
                _focusGeneration++;
                // The shared Rail owns horizontal action/season boundaries; never leave the row.
            }

            var direction = VerticalDirection(e.Key);
            if (direction == FocusNavigationDirection.None)
            {
                return;
            }

            // Logical section steps never let geometric search fall sideways at a rail/grid edge.
            MoveSectionFocus(e.OriginalSource as DependencyObject, direction);

            // Handled even when nothing lies that way: a vertical key never scrolls or moves focus sideways.
            e.Handled = true;
        }
        catch (Exception ex)
        {
            Log.Error("Detail keys", ex);
        }
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _active = true;
        // The TV may have changed since launch: refresh before any selector or readout picks a version.
        PlaybackClaims.RefreshVersionMatch();
        if (Session.Client is { } client) _ = LoadAutomaticAudioPolicyAsync(client);
        if (e.Parameter is DetailReturnEntry saved)
        {
            RestoreEntry(saved);
            return;
        }

        // TVDetailActions.swift resets its memory to Play for each page (focusResetKey); a return keeps it.
        _heroAction = null;
        _routeEntry = e.Parameter as SeriesDetailEntry;
        _openedFromRelated = e.Parameter is RelatedDetailEntry;
        _contentId = _routeEntry?.SeriesId ?? (e.Parameter as RelatedDetailEntry)?.ContentId ?? e.Parameter as string ?? string.Empty;
        Log.Info("Detail: navigated to " + _contentId);
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (Session.Client is not { } client)
        {
            return;
        }

        LoadingRing.Visibility = Visibility.Visible;
#if DEBUG_SERVER
        _debugLoadState = "loading";
#endif
        ErrorPanel.Visibility = Visibility.Collapsed;
        PageScroller.Visibility = Visibility.Visible;
        _playEpisode = null;
        _nextUpPlaybackTargetId = null;
        _nextUpPlaybackDetail = null;
        _nextUpPlaybackLoading = false;
        _playbackLoadVersion++;
        _shownSeason = null;
        _episodeLoadVersion++;
        try
        {
            // Preloaded from Home when the card had focus, so this is usually instant.
            // Cancel this page's wait, not the shared data-only prefetch in DetailFeed.
            var detail = await client.Detail.GetAsync(_contentId).WaitAsync(_pageCancellation);
            if (!_active) return;
            var entry = _routeEntry;
            if (detail.SeriesEntry is { } redirect)
            {
                try
                {
                    // TvItemDetailScreen.kt replaces episode/season routes in place. Never push a
                    // second detail entry: Back must return to the card, not redirect in a loop.
                    var parent = await client.Detail.GetAsync(redirect.SeriesId).WaitAsync(_pageCancellation);
                    if (!_active) return;
                    if (parent.IsSeries)
                    {
                        detail = parent;
                        entry = redirect;
                    }
                }
                catch (OperationCanceledException) when (_pageCancellation.IsCancellationRequested) { return; }
                catch (Exception ex)
                {
                    // Like tvSeriesDetailRedirect's defensive parent check, retain a usable leaf.
                    Log.Error("Detail series redirect", ex);
                }
            }

            _detail = detail;
            ShowHero(detail);
            ShowCast(detail);
            ShowSupportingSections(detail);
            // TvItemDetailViewModel loads recommendations after publishing the hero, never in its critical path.
            LoadingRing.Visibility = Visibility.Collapsed;
            _ = LoadSimilarAsync(detail);
            // A new load shows no collections row until its own read answers (TvItemDetailViewModel.loadDetail).
            ShowCollections(null);
            _ = LoadCollectionsAsync(detail);
            FocusRetry.Until(PlayButton, () => !_active || PlayButton.Focus(FocusState.Programmatic));

            if (detail.PlaysEpisodes)
            {
                await LoadSeasonsAsync(client.Detail, detail, entry);
            }
#if DEBUG_SERVER
            _debugLoadState = "loaded";
#endif
        }
        catch (Exception) when (_pageCancellation.IsCancellationRequested) { }
        catch (ApiException ex) when (ex.ResponseStatusCode == 404)
        {
#if DEBUG_SERVER
            _debugLoadState = "not-found";
#endif
            ShowError("This title isn't available anymore.");
        }
        catch (Exception ex)
        {
#if DEBUG_SERVER
            _debugLoadState = "failed";
#endif
            Log.Error($"Detail {_contentId} load", ex);
            ShowError($"Couldn't load this title. {ex.Message}");
        }
        finally
        {
            LoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private void ShowHero(ItemDetail detail)
    {
        _logoGrace.Stop();
        var (title, subtitle) = DetailTitle.Split(detail.Title);
        TitleText.Text = title.ToUpperInvariant();
        // TvDetailHero.kt's EpisodeHierarchyTitle keeps episode case without tracking;
        // only HeroTextTitle uppercases its split tail. Use literal colors for Native AOT.
        if (detail.Subtitle is { } episodeTitle)
        {
            SubtitleText.Text = episodeTitle;
            SubtitleText.Foreground = new SolidColorBrush(Color.FromArgb(0xF0, 0xFF, 0xFF, 0xFF));
            SubtitleText.CharacterSpacing = 0;
        }
        else
        {
            SubtitleText.Text = subtitle?.ToUpperInvariant() ?? string.Empty;
            SubtitleText.ClearValue(TextBlock.ForegroundProperty);
            SubtitleText.ClearValue(TextBlock.CharacterSpacingProperty);
        }

        SubtitleSlot.Visibility = SubtitleText.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        TitleLogo.Opacity = 0;
        // As on Home: a title with logo art waits briefly for it before showing the text title.
        TextTitle.Opacity = detail.LogoUrl is null ? 1 : 0;
        if (detail.LogoUrl is { } logo)
        {
            // The shared marquee logo cache must never own an outgoing Detail's decoded art.
            var image = Artwork.Load(logo, width: 325, height: (int)LogoHeight, priority: true, owner: _artworkOwner);
            TitleLogo.Source = image;
            _logoGrace.Start();
        }

        // Only a series fixes the slots; a movie's stack follows its synopsis (TvDetailHero.kt).
        SynopsisButton.Height = detail.IsSeries ? 56 : double.NaN;
        CreditLine.Margin = new Thickness(0, detail.IsSeries ? 13 : 6, 0, 0);
        PlaybackSummary.Margin = new Thickness(0, detail.IsSeries ? 4 : 6, 0, 0);
        Actions.Margin = new Thickness(0, detail.IsSeries ? 13 : 19, 0, 0);

        ShowEditorial(detail, null);
        CreditLine.Text = detail.CreditLine ?? string.Empty;

        ShowPlayback();
        // TvItemDetailScreen.kt reserves 170dp so episode labels never shift the round actions.
        PlayButton.Width = detail.IsSeries ? 170 : double.NaN;
        ShowFlags(detail.Flags);
        SetPageTint(null);

        if (detail.BackdropUrl is { } backdrop)
        {
            _art?.Show(backdrop);
            _ = TintFromAsync(backdrop);
        }
    }

    /// <summary>
    /// The facts line and synopsis: the title's own, or the focused episode's on a series (air date and
    /// runtime replace the show's facts; the content rating and external ratings stay;
    /// TvDetailMetadata.seriesEpisodeFactsLine).
    /// </summary>
    private void ShowEditorial(ItemDetail detail, EpisodeCard? episode)
    {
        if (episode is null)
        {
            ShowMetadata(detail.ContentRating, detail.Facts, detail.Ratings, detail.SourceTokens);
            Synopsis.Text = detail.Overview ?? string.Empty;
        }
        else
        {
            ShowMetadata(detail.ContentRating, episode.HeroFacts, detail.Ratings, episode.HeroTokens);
            Synopsis.Text = string.IsNullOrWhiteSpace(episode.Overview) ? string.Empty : episode.HeroSynopsis;
        }

        // TvExpandableSynopsis.kt previews the episode name, but the dialog gets its clean full
        // overview. The series tagline belongs only to Show mode (TvDetailHero.kt).
        _synopsisOverview = (episode is null ? detail.Overview : episode.Overview) ?? string.Empty;
        _synopsisTagline = episode is null ? detail.Tagline : null;
        _synopsisTitle = episode?.Title ?? detail.Subtitle ?? detail.Title;
        SynopsisButton.IsTabStop = !string.IsNullOrWhiteSpace(_synopsisOverview);
        foreach (var action in Actions.Items.OfType<Button>())
        {
            action.XYFocusUp = SynopsisButton.IsTabStop ? SynopsisButton : null;
        }
    }

    private string? PlayTargetId => _detail is { } detail
        ? detail.PlaysEpisodes ? _playEpisode?.ContentId : detail.PlayTargetId
        : null;

    private void ShowPlayback()
    {
        if (_detail is not { } detail)
        {
            return;
        }

        PlayLabel.Text = Core.Detail.PlayLabel.For(detail, _playEpisode);
        StartOverButton.Visibility = Core.Detail.PlayLabel.ResumeFor(detail, _playEpisode) is > 0 ? Visibility.Visible : Visibility.Collapsed;
        var targetId = detail.PlaysEpisodes ? _playEpisode?.ContentId : null;
        if (_nextUpPlaybackTargetId != targetId)
        {
            _nextUpPlaybackTargetId = targetId;
            _nextUpPlaybackDetail = null;
            _nextUpPlaybackLoading = targetId is not null && Session.Client is not null;
            var version = ++_playbackLoadVersion;
            if (targetId is not null && Session.Client is { } client)
            {
                // The episode rail has no tracks. Fetch the same focused target that Play uses,
                // reusing DetailFeed's cache when focus returns (TvItemDetailViewModel.kt).
                _ = LoadNextUpPlaybackDetailAsync(client.Detail, detail.ContentId, targetId, version);
            }
        }

        ShowPlaybackSummary();
    }

    private async Task LoadNextUpPlaybackDetailAsync(DetailFeed feed, string ownerId, string targetId, int version)
    {
        ItemDetail? playbackDetail = null;
        try
        {
            playbackDetail = await feed.GetAsync(targetId).WaitAsync(_pageCancellation);
        }
        catch (OperationCanceledException) when (_pageCancellation.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            Log.Error("Detail playback summary", ex);
        }

        // A -> B -> A can finish out of order, including after leaving this detail page.
        if (!_active || version != _playbackLoadVersion || _detail?.ContentId != ownerId || _playEpisode?.ContentId != targetId)
        {
            return;
        }

        _nextUpPlaybackDetail = playbackDetail;
        _nextUpPlaybackLoading = false;
        ShowPlaybackSummary();
    }

    private void ShowPlaybackSummary()
    {
        if (_detail is not { } detail) return;
        var playbackDetail = PlaybackDetail;
        var selection = _playbackSelections.For(playbackDetail);
        var version = playbackDetail is null ? null : PlaybackFormatting.SelectDisplayVersion(playbackDetail, selection);
        // A first rav1g open compiles its pipelines (~6.5 s on a Series X): a version that will play on rav1g starts them
        // while the viewer reads this page, once per process and off the UI thread (owner, 2026-11-26; Rav1gPrewarm).
        if (_active) Rav1gPrewarm.ForDetail(version);
        // TvItemDetailScreen.kt / TvPlaybackSelectorRow.kt share this ordinal and known-state between
        // the Audio value and subtitle Auto context. A series/season resolves only its Play episode.
        var automaticAudio = PlaybackAudioSelection.AutomaticAudioOrdinal(version, _preferredAudioLanguage,
            _audioSelectionCapabilities, _playbackSelections.PendingAudioChoiceFor(playbackDetail));
        var values = _playbackSummary.Update(detail, _playEpisode?.ContentId, _nextUpPlaybackDetail,
            _nextUpPlaybackLoading || _episodesLoading || _seasonsLoading,
            selection.FileId, selection.AudioIndex, selection.SubtitleIndex,
            automaticAudioResolutionKnown: _audioSelectionCapabilities is not null,
            automaticAudioTrackOrdinal: automaticAudio, subtitleAutoContext: _subtitleAutoContext,
            selectedEditionId: selection.EditionId);
        ShowPlaybackValue(PlaybackVersionSlot, PlaybackVersion, PlaybackVersionSkeleton, values.Version);
        ShowPlaybackValue(PlaybackAudioSlot, PlaybackAudio, PlaybackAudioSkeleton, values.Audio);
        ShowPlaybackValue(PlaybackSubtitleSlot, PlaybackSubtitle, PlaybackSubtitleSkeleton, values.Subtitles);
        ShowSelectorDescriptions(values);
    }

    private static void ShowPlaybackValue(Grid slot, TextBlock value, Border skeleton, string? text)
    {
        value.Text = text ?? string.Empty;
        value.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        skeleton.Visibility = text is null ? Visibility.Visible : Visibility.Collapsed;
        FitPlaybackValue(slot, value);
    }

    private void OnPlaybackValueSizeChanged(object sender, SizeChangedEventArgs e)
    {
        FitPlaybackValue(PlaybackVersionSlot, PlaybackVersion);
        FitPlaybackValue(PlaybackAudioSlot, PlaybackAudio);
        FitPlaybackValue(PlaybackSubtitleSlot, PlaybackSubtitle);
    }

    /// <summary>TvPlaybackSummaryItem shrinks only the value's font to 0.75 before ellipsizing; line height stays fixed.</summary>
    private static void FitPlaybackValue(Grid slot, TextBlock value)
    {
        if (slot is null || value is null || slot.ActualWidth <= 0 || value.Visibility != Visibility.Visible) return;
        // Reset to the XAML style's size without reading a resource dictionary under Native AOT.
        value.ClearValue(TextBlock.FontSizeProperty);
        var fontSize = value.FontSize;
        var measure = new TextBlock
        {
            Text = value.Text,
            FontFamily = value.FontFamily,
            FontSize = fontSize,
            FontWeight = value.FontWeight,
            CharacterSpacing = value.CharacterSpacing,
        };
        measure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        value.FontSize = fontSize * Math.Clamp(slot.ActualWidth / Math.Max(1, measure.DesiredSize.Width), 0.75, 1);
    }

    /// <summary>
    /// TvDetailHero.MetadataRow / TvFactsRow: the outlined content-rating chip leads, then facts,
    /// external ratings and the type and genres, with dots between them. Built in code: resources
    /// can't be read from code under AOT.
    /// </summary>
    private void ShowMetadata(string? contentRating, IReadOnlyList<string> facts, IReadOnlyList<DisplayRating> ratings, IReadOnlyList<string> trailing)
    {
        Metadata.Children.Clear();
        if (contentRating is not null)
        {
            Metadata.Children.Add(Chip(contentRating));
        }

        var tokens = 0;
        void Add(UIElement token)
        {
            if (tokens++ > 0)
            {
                Metadata.Children.Add(Text("·", Color.FromArgb(0x73, 0xFF, 0xFF, 0xFF)));
            }

            Metadata.Children.Add(token);
        }

        foreach (var fact in facts)
        {
            Add(Text(fact, Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)));
        }

        foreach (var rating in ratings)
        {
            Add(RatingMark.Build(rating, 12));
        }

        foreach (var token in trailing)
        {
            Add(Text(token, Color.FromArgb(0xE0, 0xFF, 0xFF, 0xFF)));
        }
    }

    private static TextBlock Text(string text, Color color) => new()
    {
        Text = text,
        FontSize = 12,
        FontWeight = Windows.UI.Text.FontWeights.Medium,
        Foreground = new SolidColorBrush(color),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// <summary>TvDetailHero.RatingChip: 0.75 px white @ 70% outline, 2.5 px corners.</summary>
    private static Border Chip(string text) => new()
    {
        BorderBrush = new SolidColorBrush(Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF)),
        BorderThickness = new Thickness(0.75),
        CornerRadius = new CornerRadius(2.5),
        Padding = new Thickness(6, 1.5, 6, 1.5),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = text, FontSize = 9, FontWeight = Windows.UI.Text.FontWeights.Black, CharacterSpacing = 30, Foreground = new SolidColorBrush(Colors.White) },
    };

    private void ShowFlags(ItemFlags flags)
    {
        // Bookmark outline, filled once it's on the watchlist.
        WatchlistIcon.Fill = flags.InWatchlist ? new SolidColorBrush(WatchlistButton.FocusState == FocusState.Unfocused ? Colors.White : Colors.Black) : null;
        AutomationProperties.SetName(WatchlistButton, flags.InWatchlist ? "Remove from watchlist" : "Add to watchlist");
        FavoriteLabel.Text = flags.IsFavorite ? "Remove from Favorites" : "Add to Favorites";
        FavoriteOutline.Visibility = flags.IsFavorite ? Visibility.Collapsed : Visibility.Visible;
        FavoriteBroken.Visibility = flags.IsFavorite ? Visibility.Visible : Visibility.Collapsed;
        WatchedLabel.Text = DetailActions.WatchedLabel(_detail?.Type ?? string.Empty, flags.Played);
        WatchedMarkIcon.Visibility = flags.Played ? Visibility.Collapsed : Visibility.Visible;
        WatchedUnmarkIcon.Visibility = flags.Played ? Visibility.Visible : Visibility.Collapsed;
    }

    private Task TintFromAsync(Uri backdrop)
    {
        AmbientTint.Apply(Wash, backdrop, tint =>
        {
            if (_detail?.BackdropUrl == backdrop) SetPageTint(tint);
        });
        return Task.CompletedTask;
    }

    private void SetPageTint(Color? sampled)
    {
        // TvItemDetailScreen.tvDetailPageSurfaceColor: one opaque tint * 0.42, never a gradient.
        byte Channel(double value) => (byte)Math.Round(value * TintStrength * 255);
        var color = sampled is { } tint
            ? Color.FromArgb(255, Channel(tint.R / 255d), Channel(tint.G / 255d), Channel(tint.B / 255d))
            : Color.FromArgb(255, Channel(0.04), Channel(0.12), Channel(0.14));
        Wash.Fill = new SolidColorBrush(color);
    }

    private static void AttachTitleShadow(TextBlock text, FrameworkElement host)
    {
        // TvDetailHero.kt's heroDisplayHero shadow is in px, not dp: Android TV density 2
        // halves blur 16 / y 4 to blur 8 / y 2 on Bale's dp-equivalent canvas.
        // A text alpha mask keeps black @ 0.55 on the glyphs, not a rectangular title slot.
        UiShadow.Attach(host, text, new UiShadow.Settings(Colors.Black, 0.55f, 8, 2));
    }

    private async Task LoadSeasonsAsync(DetailFeed feed, ItemDetail detail, SeriesDetailEntry? entry, bool? seriesOverview = null)
    {
        // TvItemDetailScreen.kt keeps the series viewport mounted even when the season request
        // fails. Only the title request owns the full-page error panel. The route's entry (a
        // season or an episode) takes the hero once; otherwise a series opens on its overview.
        _seriesOverview = seriesOverview ?? entry is null;
        _tabs = [];
        Seasons.ItemsSource = _tabs;
        EpisodesSection.Visibility = Visibility.Visible;
        _seasonsLoading = true;
        SetEpisodesLoading(false);
        var seriesId = detail.IsSeries ? detail.ContentId : detail.SeriesId;
        try
        {
            if (seriesId is not null)
            {
                var seasons = await feed.SeasonsAsync(seriesId, _pageCancellation);
                if (!_active) return;
                _tabs.AddRange(seasons.Select(season => new SeasonView(season)));
            }
        }
        catch (OperationCanceledException) when (_pageCancellation.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            Log.Error("Detail seasons", ex);
        }

        _seasonsLoading = false;
        if (!_active) return;
        Seasons.ItemsSource = _tabs.ToList();
        var entrySeason = entry?.SeasonNumber ?? detail.SeasonNumber;
        var selected = _tabs.FirstOrDefault(tab => tab.Season?.Number == entrySeason) ?? PlaySeasonTab();
        if (selected is not null)
        {
            await SelectTabAsync(selected, preferredEpisodeId: entry?.EpisodeId, focusEntry: entry?.EpisodeId is not null);
        }
        else
        {
            Episodes.ItemsSource = new List<EpisodeView>();
            SetEpisodesLoading(false);
        }
    }

    /// <summary>
    /// The initial next-up season; Show subsequently keeps the current season (TvItemDetailScreen.kt).
    /// Specials are listed first but don't open a series on their own (CatalogModels.kt).
    /// </summary>
    private SeasonChoice? PlaySeason() => PlaySeasonTab()?.Season;

    private SeasonView? PlaySeasonTab() =>
        _tabs.FirstOrDefault(tab => tab.Season?.Number == _detail?.PlaySeasonNumber)
        ?? _tabs.FirstOrDefault(tab => tab.Season is { IsSpecials: false })
        ?? _tabs.FirstOrDefault();

    /// <summary>A series page whose hero shows the series itself, not an episode.</summary>
    private bool ShowingSeriesOverview => _seriesOverview && _detail?.IsSeries == true;

    /// <summary>Show / Season modes follow focus, not a press (TvSeasonPicker.kt).</summary>
    private async Task SelectTabAsync(SeasonView tab, bool focusEdge = false, int edge = 0,
        string? preferredEpisodeId = null, bool focusEntry = false, bool reload = false)
    {
        if (_detail is not { } detail || Session.Client is not { } client)
        {
            return;
        }

        _selectedTab = tab;
        UpdateTabs();
        var season = tab.Season ?? _tabs.Select(view => view.Season).FirstOrDefault(choice => choice?.Number == _shownSeason) ?? PlaySeason();
        // TvItemDetailViewModel.kt uses request generations even when selection returns to the
        // already-loaded season: A -> B -> A must invalidate B without reloading or clearing A.
        var version = ++_episodeLoadVersion;
        if (season is null)
        {
            _swapping = false;
            _shownSeason = null;
            Episodes.ItemsSource = new List<EpisodeView>();
            _episodesRail.Remembered = null;
            SetPlayEpisode(null);
            ShowEditorial(detail, null);
            SetEpisodesLoading(false);
            return;
        }

        if (!reload && season.Number == _shownSeason && Episodes.Items.Count > 0)
        {
            _swapping = false;
            SetEpisodesLoading(false);
            if (ShowingSeriesOverview && Episodes.ItemsSource is List<EpisodeView> existing)
            {
                var shown = existing.Select(view => view.Episode).ToList();
                SetPlayEpisode(shown.FirstOrDefault(episode => episode.ContentId == preferredEpisodeId) ?? DetailEpisodes.NextUp(shown));
            }

            ShowEditorial(detail, ShowingSeriesOverview ? null : _playEpisode);
            return;
        }

        // TvItemDetailScreen.kt keeps a loaded series rail mounted while the next season loads.
        // Leave its remembered card, Play target and editorial intact until a successful response.
        _swapping = focusEdge;
        SetEpisodesLoading(true);
        IReadOnlyList<EpisodeCard>? episodes = null;
        try
        {
            var seriesId = detail.IsSeries ? detail.ContentId : detail.SeriesId;
            episodes = seriesId is null ? [] : await client.Detail.EpisodesAsync(seriesId, season.Number, _pageCancellation);
        }
        catch (OperationCanceledException) when (_pageCancellation.IsCancellationRequested) { return; }
        catch (Exception ex)
        {
            Log.Error("Detail episodes", ex);
        }

        // A -> B -> A can complete out of order. Season number alone isn't a request identity.
        if (version != _episodeLoadVersion)
        {
            return;
        }

        if (episodes is null)
        {
            // TvItemDetailViewModel.kt's quiet-failure contract: _shownSeason still identifies
            // the loaded rail. Revert only the season selection, never keyboard focus.
            if (_selectedTab?.Season is not null && _shownSeason is { } loadedSeason
                && _tabs.FirstOrDefault(view => view.Season?.Number == loadedSeason) is { } loadedTab)
            {
                _selectedTab = loadedTab;
                UpdateTabs();
            }

            _swapping = false;
            SetEpisodesLoading(false);
            return;
        }

        var suggested = episodes.FirstOrDefault(episode => episode.ContentId == preferredEpisodeId) ?? DetailEpisodes.NextUp(episodes);
        var views = episodes.Select(episode => new EpisodeView(episode, episode.ContentId == suggested?.ContentId, _artworkOwner)).ToList();
        var target = focusEdge && views.Count > 0
            ? edge > 0 ? views[0] : views[^1]
            : views.FirstOrDefault(view => view.Episode.ContentId == suggested?.ContentId);
        // TvDetailEpisodeRail.kt hands focus to the replacement target. Keeping the old rail
        // mounted lets the viewer enter it while loading, not only through an edge transition.
        var focusRail = focusEdge || IsWithin(FocusManager.GetFocusedElement() as DependencyObject, Episodes);
        _swapping = focusRail;
        _shownSeason = season.Number;
        Episodes.ItemsSource = views;
        _episodesRail.Remembered = target;
        SetPlayEpisode(target?.Episode);
        ShowEditorial(_detail ?? detail, ShowingSeriesOverview ? null : _playEpisode);
        SetEpisodesLoading(false);
        _swapping = false;
        if (target is not null)
        {
            // TvDetailEpisodeRail.kt centers the route/suggested episode once per season, not
            // after every Left/Right. Rail retains its normal pin-on-focus behavior afterwards.
            RevealEpisode(target, focusRail || (focusEntry && target.Episode.ContentId == preferredEpisodeId), center: !focusEdge);
        }
        else if (focusRail)
        {
            FocusRetry.Until(Seasons, () => _seasonsRail.Focus());
        }
    }

    private void SetEpisodesLoading(bool loading)
    {
        _episodesLoading = loading;
        // TvItemDetailScreen.kt waits for both requests. Focusing Show while seasons are still
        // loading must not replace the empty rail's skeleton with the final empty message.
        var pending = loading || _seasonsLoading;
        var empty = Episodes.Items.Count == 0;
        EpisodesLoading.Visibility = pending && empty ? Visibility.Visible : Visibility.Collapsed;
        NoEpisodes.Visibility = !pending && empty ? Visibility.Visible : Visibility.Collapsed;
        ShowPlaybackSummary();
    }

    private void OnEpisodesLoadingSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // TvSeriesEpisodeRailSkeleton clips to its footprint, without changing the real rail's
        // shared focus envelope. Use the host's actual width so the fifth card clips on resize.
        if (sender is FrameworkElement skeleton)
        {
            skeleton.Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
        }
    }

    private void SetPlayEpisode(EpisodeCard? episode)
    {
        _playEpisode = episode;
        if (Episodes.ItemsSource is List<EpisodeView> views)
        {
            foreach (var view in views)
            {
                view.SetCurrent(view.Episode.ContentId == episode?.ContentId);
            }
        }

        ShowPlayback();
    }

    private void RevealEpisode(EpisodeView target, bool focus, bool center)
    {
        var version = _episodeLoadVersion;
        Episodes.ScrollIntoView(target);
        FocusRetry.Until(Episodes, () =>
        {
            if (version != _episodeLoadVersion)
            {
                return true;
            }

            var container = Episodes.ItemsPanelRoot?.Children.OfType<ContentControl>().FirstOrDefault(item => ReferenceEquals(item.Content, target));
            var scroller = FindChild<ScrollViewer>(Episodes);
            if (container is null || container.ActualWidth == 0 || scroller is null || scroller.ViewportWidth == 0)
            {
                return false;
            }

            if (focus)
            {
                _episodesRail.Pin = !center;
                try
                {
                    if (!_episodesRail.FocusItem(target, FocusState.Keyboard))
                    {
                        return false;
                    }
                }
                finally
                {
                    _episodesRail.Pin = true;
                }
            }

            if (center)
            {
                var x = container.TransformToVisual(scroller).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
                scroller.ChangeView(scroller.HorizontalOffset + x + container.ActualWidth / 2 - scroller.ViewportWidth / 2, null, null, true);
            }

            _swapping = false;
            return true;
        });
    }

    private void UpdateTabs()
    {
        if (Seasons.ItemsPanelRoot is null)
        {
            Seasons.UpdateLayout();
        }

        // Under AOT the containers don't come back as ContentPresenter; go by each tab's DataContext.
        foreach (var container in (IEnumerable<UIElement>?)Seasons.ItemsPanelRoot?.Children ?? Array.Empty<UIElement>())
        {
            if (FindChild<ToggleButton>(container) is { DataContext: SeasonView view } tab)
            {
                tab.IsChecked = ReferenceEquals(view, _selectedTab);
            }
        }
    }

    /// <summary>A tab realized after the selection changed picks up its checked state here.</summary>
    private void OnTabLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton { DataContext: SeasonView view } tab)
        {
            tab.IsChecked = ReferenceEquals(view, _selectedTab);
        }
    }

    /// <summary>Right past the last episode continues into the next season, Left past the first into the previous one.</summary>
    private async Task StepSeasonAsync(int step)
    {
        // TvItemDetailViewModel.kt deduplicates pending carousel edge loads. The mounted old
        // rail can still receive Right/Left repeats, but they must not restart that request.
        if (_seasonsLoading || _episodesLoading) return;
        try
        {
            var seasons = _tabs.Where(tab => tab.Season is not null).ToList();
            var index = seasons.FindIndex(tab => tab.Season!.Number == _shownSeason);
            if (index < 0 || index + step < 0 || index + step >= seasons.Count)
            {
                return;
            }

            await SelectTabAsync(seasons[index + step], focusEdge: true, edge: step);
        }
        catch (Exception ex)
        {
            Log.Error("Season step", ex);
        }
    }

    private void OnEpisodeFocused(EpisodeView? view)
    {
        if (view is null || _detail is not { } detail)
        {
            return;
        }

        // Focusing an episode selects its season's tab and puts the episode in the hero.
        _seriesOverview = false;
        if (_tabs.FirstOrDefault(tab => tab.Season?.Number == view.Episode.SeasonNumber) is { } tab && !ReferenceEquals(tab, _selectedTab))
        {
            _selectedTab = tab;
            UpdateTabs();
        }

        // TvItemDetailScreen.kt activates the focused episode for Play/Resume AND Start Over,
        // not just for the facts and synopsis. Show-level mutations still target the series.
        SetPlayEpisode(view.Episode);
        ShowEditorial(detail, view.Episode);
    }

    private void ShowCast(ItemDetail detail)
    {
        CastSection.Visibility = detail.ShowsSupportingSections && detail.Cast.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        // TvCastCrewSection.kt caps the rail at 24 people, preserving the server's cast order.
        Cast.ItemsSource = detail.Cast.Take(24).Select(member => new CastView(member, _artworkOwner)).ToList();
        VisualStateManager.GoToState(this, detail.IsSeries ? "SeriesBody" : "LeafBody", useTransitions: false);
    }

    private async void OnSeasonFocus(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SeasonView view } && !ReferenceEquals(view, _selectedTab))
        {
            try
            {
                // TvItemDetailScreen.kt's onSeasonSelected: a season pick puts its episode in the hero.
                _seriesOverview = false;
                await SelectTabAsync(view);
            }
            catch (Exception ex)
            {
                Log.Error("Season load", ex);
            }
        }
    }

    private async void OnSeasonClick(object sender, RoutedEventArgs e)
    {
        // A press re-checks the selected toggle; it can also retry an empty/failed season.
        UpdateTabs();
        if (sender is FrameworkElement { DataContext: SeasonView view }
            && (!ReferenceEquals(view, _selectedTab) || Episodes.Items.Count == 0))
        {
            try
            {
                _seriesOverview = false;
                await SelectTabAsync(view);
            }
            catch (Exception ex)
            {
                Log.Error("Season click", ex);
            }
        }
    }

    private static bool IsWithin(DependencyObject? element, DependencyObject ancestor)
    {
        for (var node = element; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, ancestor))
            {
                return true;
            }
        }

        return false;
    }

    private void ScrollTo(double offset) => PageScroller.ChangeView(null, Math.Max(0, offset), null);

    /// <summary>
    /// A body section's top settles 18% down the screen when focus enters it (detailBodySectionAnchor), higher only
    /// when a section that fits would otherwise leave its captions in Xbox's bottom title-safe inset
    /// (TVDetailFocusScroll reveals complete sections). Lateral steps still belong to Rail.
    /// </summary>
    private void AnchorSection(FrameworkElement section)
    {
        var top = section.TransformToVisual(PageContent).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
        ScrollTo(DetailFocusScroll.Target(top, section.ActualHeight, PageScroller.ViewportHeight,
            PageScroller.ScrollableHeight, top - PageScroller.ViewportHeight * SectionAnchor));
    }

    private void OnCardFocus(object sender, RoutedEventArgs e) => ApplyCardFocus(e.OriginalSource as ContentControl, true);

    private void OnCardBlur(object sender, RoutedEventArgs e) => ApplyCardFocus(e.OriginalSource as ContentControl, false);

    private static void ApplyCardFocus(ContentControl? item, bool focused)
    {
        if (!focused && item is not null && CardFocus.IsRetained(item)) return;
        if (item?.ContentTemplateRoot is not FrameworkElement root)
        {
            return;
        }

        if (item.Content is EpisodeView)
        {
            // TvDetailEpisodeRail.kt deliberately omits the shared card halo: 3px inside
            // white@0.9 border and a 1.04 still-only lift, with a 180ms animation.
            if (root.FindName("EpisodeFocusRing") is UIElement ring)
            {
                ring.Opacity = focused ? 1 : 0;
            }

            if (root.FindName("Art") is FrameworkElement art)
            {
                art.ScaleTransition ??= new Vector3Transition { Duration = TimeSpan.FromMilliseconds(180) };
                art.CenterPoint = new Vector3((float)art.ActualWidth / 2, (float)art.ActualHeight / 2, 0);
                var scale = focused ? CardRailMetrics.EpisodeScale : 1;
                art.Scale = new Vector3(scale, scale, 1);
            }
        }
        else if (item.Content is TrailerView)
        {
            ApplyTrailerFocus(root, focused);
        }
        else if (item.Content is CollectionExploreAllView)
        {
            // TvExploreAllCard.kt: a poster end card lifts 1.10 and brightens, as on Home (BrowsePage.ApplyTileFocus).
            CardFocus.Apply(item, focused, 1.10f);
            if (root.FindName("ExploreAll") is Control surface) VisualStateManager.GoToState(surface, focused ? "Focused" : "Resting", false);
        }
        else if (item.Content is CardView)
        {
            CardFocus.Apply(item, focused);
        }
        else if (item.Content is CastView)
        {
            CardFocus.Apply(item, focused);
            if (root.FindName("CastName") is TextBlock name)
            {
                name.Foreground = new SolidColorBrush(Color.FromArgb(focused ? (byte)255 : (byte)0xE0, 255, 255, 255));
            }
        }
    }

    private async void OnPlayClick(object sender, RoutedEventArgs e)
    {
        // TvItemDetailScreen.kt never plays an empty series container while its target loads.
        if (PlayTargetId is { } target) await OpenPlayerAsync(target, null, fromEpisode: false);
    }

    private async void OnStartOverClick(object sender, RoutedEventArgs e)
    {
        if (PlayTargetId is { } target) await OpenPlayerAsync(target, 0.0, fromEpisode: false);
    }

    private async void OnEpisodeClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is EpisodeView view) await PlayEpisodeAsync(view);
    }

    /// <summary>
    /// TvDetailEpisodeRail.kt's onEpisodeSelected and tvOS quickPlayEpisode: the episode plays from its own saved position
    /// (startFromBeginning false), with the series page's return focus on its card. Keyboard and gamepad A reach this
    /// through CardMenuHost, which swallows their ItemClick; a pointer click still raises ItemClick.
    /// </summary>
    private Task PlayEpisodeAsync(EpisodeView view) => OpenPlayerAsync(view.Episode.ContentId, null, fromEpisode: true);

    private void OnMenuCardChanged(object item)
    {
        if (item is EpisodeView view)
        {
            if (_playEpisode?.ContentId == view.Episode.ContentId) SetPlayEpisode(view.Episode);
            // Container aggregate flags are re-read on the next visit, without reloading or replacing this rail.
            if (_detail is { } detail) Session.Client?.Detail.Forget(detail.ContentId);
        }
        else if (item is CardView card)
        {
            _similarCards = _similarCards.Select(existing => existing.ContentId == card.Card.ContentId ? card.Card : existing).ToList();
        }
    }

    private static FocusNavigationDirection VerticalDirection(VirtualKey key) => key switch
    {
        VirtualKey.Up or VirtualKey.GamepadDPadUp or VirtualKey.GamepadLeftThumbstickUp => FocusNavigationDirection.Up,
        VirtualKey.Down or VirtualKey.GamepadDPadDown or VirtualKey.GamepadLeftThumbstickDown => FocusNavigationDirection.Down,
        _ => FocusNavigationDirection.None,
    };

    private void OnSynopsisClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_synopsisOverview))
        {
            return;
        }

        FullSynopsisTitle.Text = _synopsisTitle;
        FullSynopsisTagline.Text = _synopsisTagline ?? string.Empty;
        FullSynopsisTagline.Visibility = string.IsNullOrWhiteSpace(_synopsisTagline) ? Visibility.Collapsed : Visibility.Visible;
        FullSynopsis.Text = _synopsisOverview;
        MorePanel.Visibility = Visibility.Collapsed;
        SynopsisPanel.Visibility = Visibility.Visible;
        ResizeSynopsisDialog();
        OpenDialog();
        SynopsisScroller.ChangeView(null, 0, null, true);
        FocusRetry.Until(SynopsisScroller, () => SynopsisScroller.Focus(FocusState.Programmatic));
    }

    private void OnMoreClick(object sender, RoutedEventArgs e)
    {
        if (_detail is not { } detail)
        {
            return;
        }

        ShowFlags(detail.Flags);
        var season = _selectedTab?.Season;
        // TvItemDetailScreen.kt: the season's watched action shows while the hero shows an episode;
        // the series overview offers only the whole series, and Show Series Info leads back to it.
        SeasonWatchedItem.Visibility = detail.IsSeries && !ShowingSeriesOverview && season is { EpisodeCount: > 0, ContentId.Length: > 0 }
            ? Visibility.Visible : Visibility.Collapsed;
        ShowSeriesInfoItem.Visibility = detail.IsSeries && !ShowingSeriesOverview ? Visibility.Visible : Visibility.Collapsed;
        if (season is not null)
        {
            SeasonWatchedLabel.Text = $"Mark {season.Title} {(season.Played ? "Unwatched" : "Watched")}";
            SeasonMarkIcon.Visibility = season.Played ? Visibility.Collapsed : Visibility.Visible;
            SeasonUnmarkIcon.Visibility = season.Played ? Visibility.Visible : Visibility.Collapsed;
        }

        var hasSeries = detail.Type is "episode" or "season" && !string.IsNullOrWhiteSpace(detail.SeriesId);
        SeriesItem.Visibility = hasSeries ? Visibility.Visible : Visibility.Collapsed;
        SeasonItem.Visibility = hasSeries && detail.Type == "episode" && detail.SeasonNumber is > 0 ? Visibility.Visible : Visibility.Collapsed;
        GoToSeasonLabel.Text = $"Go to Season {detail.SeasonNumber}";
        MorePanel.Visibility = Visibility.Visible;
        SynopsisPanel.Visibility = Visibility.Collapsed;
        OpenDialog();
        // TvOptionDialog.kt focuses the first enabled option.
        var first = ShowSeriesInfoItem.Visibility == Visibility.Visible ? ShowSeriesInfoItem : FavoriteItem;
        FocusRetry.Until(first, () => first.Focus(FocusState.Programmatic));
    }

    /// <summary>More > Show Series Info: the hero returns to the series and its suggested episode (TvItemDetailScreen.kt).</summary>
    private async void OnShowSeriesInfoClick(object sender, RoutedEventArgs e)
    {
        CloseDialog();
        if (_detail is not { IsSeries: true } detail) return;
        _seriesOverview = true;
        try
        {
            if (PlaySeasonTab() is { } tab) await SelectTabAsync(tab, preferredEpisodeId: detail.PlayTargetId);
            else ShowEditorial(detail, null);
        }
        catch (Exception ex)
        {
            Log.Error("Show series info", ex);
        }
    }

    private void OpenDialog()
    {
        // TvOptionDialog.kt / TvExpandableSynopsis.kt own a modal focus boundary. Disabling
        // only the underlying viewport keeps vertical focus searches out of the page rails.
        _lastFocused = FocusManager.GetFocusedElement() as Control ?? _lastFocused;
        DialogLayer.Visibility = Visibility.Visible;
        PageScroller.IsEnabled = false;
    }

    private void CloseDialog()
    {
        var opener = MorePanel.Visibility == Visibility.Visible ? MoreButton : SynopsisButton;
        DialogLayer.Visibility = Visibility.Collapsed;
        PageScroller.IsEnabled = true;

        // TvItemDetailScreen.kt / TvExpandableSynopsis.kt return to the dialog's opener.
        FocusRetry.Until(PageContent, () => !_active || FocusAction(opener));
    }

    public bool OnBack()
    {
        if (SelectorMenu.IsOpen)
        {
            CloseSelectorMenu();
            return true;
        }

        if (DialogLayer.Visibility != Visibility.Visible)
        {
            return false;
        }

        CloseDialog();
        return true;
    }

    public void RestoreFocus() => RestoreSectionFocus();

    private void OnDialogBackgroundTapped(object sender, TappedRoutedEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, DialogLayer))
        {
            CloseDialog();
            e.Handled = true;
        }
    }

    private void OnRootSizeChanged(object sender, SizeChangedEventArgs e) => ResizeSynopsisDialog();

    private void ResizeSynopsisDialog()
    {
        // TvExpandableSynopsis.kt uses 62% of the window width and 72% of its height.
        if (SynopsisPanel is not null)
        {
            SynopsisPanel.Width = Root.ActualWidth * 0.62;
            SynopsisPanel.Height = Root.ActualHeight * 0.72;
        }
    }

    private void OnDialogPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (DialogLayer.Visibility != Visibility.Visible)
        {
            return;
        }

        try
        {
            if (e.Key is VirtualKey.Escape or VirtualKey.Back or VirtualKey.GamepadB)
            {
                CloseDialog();
                e.Handled = true;
                return;
            }

            var synopsis = SynopsisPanel.Visibility == Visibility.Visible;
            if (synopsis && e.Key is VirtualKey.Enter or VirtualKey.Space or VirtualKey.GamepadA)
            {
                CloseDialog();
                e.Handled = true;
                return;
            }

            var direction = VerticalDirection(e.Key);
            if (direction != FocusNavigationDirection.None)
            {
                if (synopsis)
                {
                    var step = direction == FocusNavigationDirection.Up ? -180 : 180;
                    SynopsisScroller.ChangeView(null, Math.Clamp(SynopsisScroller.VerticalOffset + step, 0, SynopsisScroller.ScrollableHeight), null);
                }
                else
                {
                    // First/last rows stop; Up/Down never wrap into another column or the page.
                    var rows = MoreOptions.Children.OfType<Button>().Where(row => row.Visibility == Visibility.Visible).ToList();
                    var focused = FocusManager.GetFocusedElement();
                    var edge = direction == FocusNavigationDirection.Up ? rows.FirstOrDefault() : rows.LastOrDefault();
                    if (!ReferenceEquals(focused, edge))
                    {
                        FocusManager.TryMoveFocus(direction);
                    }
                }

                e.Handled = true;
            }
            else if (e.Key is VirtualKey.Left or VirtualKey.Right or VirtualKey.GamepadDPadLeft or VirtualKey.GamepadDPadRight
                or VirtualKey.GamepadLeftThumbstickLeft or VirtualKey.GamepadLeftThumbstickRight)
            {
                e.Handled = true;
            }
        }
        catch (Exception ex)
        {
            Log.Error("Detail dialog keys", ex);
        }
    }

    private void OnMoreRowFocus(object sender, RoutedEventArgs e) => RecolorMenuIcons(sender as DependencyObject, true);

    private void OnMoreRowBlur(object sender, RoutedEventArgs e) => RecolorMenuIcons(sender as DependencyObject, false);

    private static void RecolorMenuIcons(DependencyObject? node, bool focused)
    {
        if (node is null)
        {
            return;
        }

        if (node is Windows.UI.Xaml.Shapes.Shape { Stroke: not null } shape)
        {
            shape.Stroke = new SolidColorBrush(focused ? Color.FromArgb(255, 11, 11, 12) : Color.FromArgb(255, 237, 237, 237));
        }

        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(node); index++)
        {
            RecolorMenuIcons(VisualTreeHelper.GetChild(node, index), focused);
        }
    }

    private async void OnWatchlistClick(object sender, RoutedEventArgs e) =>
        await ToggleAsync(flags => flags with { InWatchlist = !flags.InWatchlist }, (feed, id, flags) => feed.SetWatchlistAsync(id, flags.InWatchlist));

    private async void OnFavoriteClick(object sender, RoutedEventArgs e)
    {
        CloseDialog();
        await ToggleAsync(flags => flags with { IsFavorite = !flags.IsFavorite }, (feed, id, flags) => feed.SetFavoriteAsync(id, flags.IsFavorite));
    }

    private async void OnWatchedClick(object sender, RoutedEventArgs e)
    {
        CloseDialog();
        await ToggleAsync(flags => flags with { Played = !flags.Played }, (feed, id, flags) => feed.SetPlayedAsync(id, flags.Played), refreshWatched: true);
    }

    private async void OnSeasonWatchedClick(object sender, RoutedEventArgs e)
    {
        var season = _selectedTab?.Season;
        CloseDialog();
        if (_busy || season is null || season.ContentId.Length == 0 || Session.Client is not { } client)
        {
            return;
        }

        _busy = true;
        ActionStatus.Text = string.Empty;
        try
        {
            // The existing Kiota watched/{id} endpoint accepts a season's content ID and
            // expands it server-side. Never fan out per-episode writes (TvItemDetailViewModel.kt).
            await client.Detail.SetPlayedAsync(season.ContentId, !season.Played);
            client.Detail.Forget(season.ContentId);
            await RefreshWatchedAsync();
        }
        catch (Exception ex)
        {
            Log.Error("Detail season watched", ex);
            ActionStatus.Text = "Couldn't update that. Try again.";
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Flips a flag at once and tells the server; puts it back if the server refuses.</summary>
    private async Task ToggleAsync(Func<ItemFlags, ItemFlags> change, Func<DetailFeed, string, ItemFlags, Task> send, bool refreshWatched = false)
    {
        if (_busy || _detail is not { } detail || Session.Client is not { } client)
        {
            return;
        }

        _busy = true;
        var before = detail.Flags;
        var after = change(before);
        _detail = detail with { Flags = after };
        ShowFlags(after);
        ActionStatus.Text = string.Empty;
        try
        {
            await send(client.Detail, detail.ContentId, after);
            client.Detail.Forget(detail.ContentId);
            if (refreshWatched)
            {
                await RefreshWatchedAsync();
            }
        }
        catch (Exception ex)
        {
            Log.Error("Detail toggle", ex);
            _detail = detail with { Flags = before };
            ShowFlags(before);
            ActionStatus.Text = "Couldn't update that. Try again.";
        }
        finally
        {
            _busy = false;
        }
    }

    private async Task RefreshWatchedAsync()
    {
        if (!_active || _detail is not { } detail || Session.Client is not { } client)
        {
            return;
        }

        try
        {
            // Aggregate flags and per-episode resume state come from the server after a
            // season/series mutation, including rewatches the container write leaves intact.
            client.Detail.Forget(detail.ContentId);
            var refreshed = await client.Detail.GetAsync(detail.ContentId).WaitAsync(_pageCancellation);
            if (!_active || _detail?.ContentId != detail.ContentId)
            {
                return;
            }

            _detail = refreshed;
            ShowFlags(refreshed.Flags);
            ShowPlayback();
            if (!detail.PlaysEpisodes)
            {
                return;
            }

            var seriesId = detail.IsSeries ? detail.ContentId : detail.SeriesId;
            if (seriesId is null)
            {
                return;
            }

            var seasons = await client.Detail.SeasonsAsync(seriesId, _pageCancellation);
            if (!_active) return;
            var selectedNumber = _selectedTab?.Season?.Number;
            var activeEpisode = _playEpisode?.ContentId;
            _tabs = seasons.Select(season => new SeasonView(season)).ToList();
            Seasons.ItemsSource = _tabs;
            var selected = _tabs.FirstOrDefault(tab => tab.Season?.Number == selectedNumber) ?? PlaySeasonTab();
            if (selected is not null)
            {
                await SelectTabAsync(selected, preferredEpisodeId: activeEpisode, reload: true);
            }
        }
        catch (OperationCanceledException) when (_pageCancellation.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // A successful write must not be rolled back just because its subsequent read failed.
            Log.Error("Detail watched refresh", ex);
            ActionStatus.Text = "Updated, but couldn't refresh episodes. Try again.";
        }
    }

    private void OnSeriesClick(object sender, RoutedEventArgs e)
    {
        CloseDialog();
        if (_detail?.SeriesId is { } seriesId)
        {
            Frame.Navigate(typeof(DetailPage), seriesId);
        }
    }

    private void OnGoToSeasonClick(object sender, RoutedEventArgs e)
    {
        CloseDialog();
        if (_detail is { SeriesId: { } seriesId, SeasonNumber: { } season })
        {
            Frame.Navigate(typeof(DetailPage), new SeriesDetailEntry(seriesId, season, null));
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        PageScroller.Visibility = Visibility.Collapsed;
        ErrorPanel.Visibility = Visibility.Visible;
        RetryButton.Focus(FocusState.Programmatic);
    }

    private async void OnRetryClick(object sender, RoutedEventArgs e) => await LoadAsync();

    private static T? FindChild<T>(DependencyObject parent) where T : DependencyObject
    {
        if (parent is T self)
        {
            return self;
        }

        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            if (FindChild<T>(VisualTreeHelper.GetChild(parent, i)) is { } match)
            {
                return match;
            }
        }

        return null;
    }
}
