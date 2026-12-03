using System.Numerics;
using Bale.Core.Browse;
using Bale.Core.Detail;
using Bale.Xbox.Controls;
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

    private readonly TitleBlock? _defaultEditorial;
    private readonly VideoDetailsStrip? _defaultVideoDetails;
    private TitleBlock Editorial => _defaultEditorial!;
    private Image TitleLogo => Editorial.Logo;
    private StackPanel TextTitle => Editorial.HeadingGroup;
    private TextBlock CreditLine => Editorial.Credit;

    private ListView Episodes => EpisodesSectionRail.List;
    private ListView Cast => CastSection.List;
    private ListView Trailers => TrailersSection.List;
    private ListView Similar => SimilarSection.List;

    private DetailPreviewLayout? CompactDetail { get; } =
#if DEBUG_SERVER
        DebugLayoutPreview.CompactDetail;
#else
        null;
#endif

    private ItemDetail? _routedEpisode;
    private PlaybackSummaryValues _compactPlayback = PlaybackSummaryValues.Empty;

    private CompactHeroLayer? SharedHero(bool create = false) => (Frame as PageFrame)?.GetDetailHero(this, create);

    internal bool UsesLayoutV2 { get; }
    internal bool CompactLayout => UsesLayoutV2 || CompactDetail is not null;

    private bool UsesSeriesLayout(ItemDetail detail) => CompactLayout ? detail.PlaysEpisodes : detail.IsSeries;

    /// <summary>TvDetailHero's 0.42 sampled-tint strength over black.</summary>
    private const double TintStrength = 0.42;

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
#if DEBUG_SERVER
        var debugStarted = DebugDetailOpenTiming.Shared.Now();
#endif
        _pageCancellation = _pageWork.Token;
        InitializeComponent();
#if DEBUG_SERVER
        DebugDetailOpenTiming.Shared.Span("init", debugStarted);
#endif
        PlaybackMenus.Register(this);
        _cardMenu = new CardMenuHost(this, PageScroller, item =>
        {
            if (item is EpisodeView episode) _ = PlayEpisodeAsync(episode);
            else if (IsCollectionsItem(item)) OpenCollectionsItem(item);
            else OpenSimilar(item);
        });
        _cardMenu.Changed += OnMenuCardChanged;
        Loaded += OnDetailLoaded;
        Unloaded += OnDetailUnloaded;

        // Show / Season tabs reveal the focused tab without pinning; entering lands on the selected one.
        _seasonsRail = Rail.Attach(Seasons);
        _seasonsRail.Pin = false;
        _seasonsRail.Center = true;
        _seasonsRail.EntryItem = () => _selectedTab;
        _seasonsRail.Entered += () => ScrollTo(0);

        _episodesRail = EpisodesSectionRail.Attach();
        _episodesRail.Entered += () => ScrollTo(0);
        _episodesRail.ItemFocused += (_, item) => OnEpisodeFocused(item as EpisodeView);
        _episodesRail.EdgeReached += step => _ = StepSeasonAsync(step);

        _castRail = CastSection.Attach();
        _castRail.Entered += () =>
        {
            if (!_swapping)
            {
                AnchorSection(CastSection);
            }
        };

        _trailersRail = TrailersSection.Attach();
        _trailersRail.Entered += () => AnchorSection(TrailersSection);
        _similarRail = SimilarSection.Attach();
        _similarRail.Entered += () => AnchorSection(SimilarSection);
        CollectionsSection.ItemsSource = _collectionTiles;
        _collectionsRail = CollectionsSection.Attach();
        _collectionsRail.Entered += () => AnchorSection(CollectionsSection);
        // The section joins the page only once it has a row (PlaceCollectionsSection).
        SupportingSections.Children.Remove(CollectionsSection);
#if DEBUG_SERVER
        var debugV2 = DebugDetailOpenTiming.Shared.Now();
#endif
        UsesLayoutV2 = LayoutV2.Enabled && TryConfigureLayoutV2();
#if DEBUG_SERVER
        DebugDetailOpenTiming.Shared.Span("v2setup", debugV2);
#endif
        if (!UsesLayoutV2 && CompactDetail is { } compact)
        {
            _castRail.SlotLayout = RailSlotLayout.HomePoster;
            _episodesRail.SlotLayout = RailSlotLayout.HomeLandscape;
            _trailersRail.SlotLayout = RailSlotLayout.HomeLandscape;
            _similarRail.SlotLayout = RailSlotLayout.HomePoster;
            _collectionsRail.SlotLayout = RailSlotLayout.HomePoster;

            var screen = compact.Screen;
            Background = null;
            Wash.Visibility = ArtBox.Visibility = Visibility.Collapsed;
            Hero.HorizontalAlignment = HorizontalAlignment.Stretch;
            PlaybackBlock.Height = 0;
            PlaybackBlock.Margin = new Thickness(0);
            ActionsRow.Margin = new Thickness(0);
            Actions.Height = screen.Type.Actions;
            // The status uses the free space beside the shared strip. Reserve no height in the stack.
            ActionsRow.Children.Remove(ActionStatus);
            ActionStatus.Margin = new Thickness(0, screen.StripTop, RailSlotLayout.XboxSafeInset, 0);
            ActionStatus.Height = screen.Type.VideoDetails;
            ActionStatus.VerticalAlignment = VerticalAlignment.Top;
            ActionStatus.HorizontalAlignment = HorizontalAlignment.Right;
            ActionStatus.TextTrimming = TextTrimming.CharacterEllipsis;
            ActionStatus.IsHitTestVisible = false;
            Root.Children.Insert(Root.Children.IndexOf(PageScroller) + 1, ActionStatus);
            PageScroller.ViewChanged += (_, _) => UpdateCompactHeroScroll();

            // The season band heads the episode row on the Detail line; the rail follows it by the heading gap.
            EpisodesSection.Margin = new Thickness(0, compact.EpisodePlacement.Gap, 0, 0);
            SeasonBand.Height = screen.SeasonBandHeight;
            EpisodeRailBand.Margin = new Thickness(0, screen.HeaderGap, 0, 0);
            // An empty season keeps the heading and the band with its message inside, as TvItemDetailScreen.kt keeps the
            // rail footprint and tabs mounted on empty or failed loads: the first screen never changes with the season.
            _supportingSectionGap = SupportingSections.Spacing;
            _detailFactsInset = DetailsSection.Margin;
            SupportingSections.Spacing = 0;
        }

        if (!CompactLayout)
        {
            _defaultEditorial = new TitleBlock { HorizontalAlignment = HorizontalAlignment.Left };
            _defaultVideoDetails = new VideoDetailsStrip();
            Hero.Children.Insert(0, _defaultEditorial);
            AttachSynopsis(_defaultEditorial);
            PlaybackBlock.Children.Add(_defaultVideoDetails);
            _defaultVideoDetails.UsePlaybackSummary();
            TitleLogo.ImageOpened += OnLogoOpened;
            TitleLogo.ImageFailed += OnLogoFailed;
            _logoGrace.Tick += OnLogoGrace;
        }
        if (!UsesLayoutV2)
        {
            ActionButton.Attach(StartOverButton);
            ActionButton.Attach(EditionSelector);
            ActionButton.Attach(VersionSelector);
            ActionButton.Attach(AudioSelector);
            ActionButton.Attach(SubtitleSelector);
            ActionButton.Attach(WatchlistButton);
            ActionButton.Attach(MoreButton);
        }
        SynopsisReader.Dismissed += RestoreSynopsisFocus;
        SelectorMenu.Chosen += OnPlaybackOptionChosen;
        SelectorMenu.Dismissed += DismissSelectorMenu;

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

        PageContent.GotFocus += (_, args) => _lastFocused = args.OriginalSource as Control ?? _lastFocused;

        // The page moves only by the anchors above, never by a focused element's own bring-into-view.
        PageContent.BringIntoViewRequested += (_, args) => args.Handled = true;
        PageScroller.PreviewKeyDown += OnPagePreviewKeyDown;
        MorePopover.ActionSelected += OnMoreActionSelected;
        MorePopover.Dismissed += () => HideMorePopover(restoreFocus: true);
#if DEBUG_SERVER
        DebugDetailOpenTiming.Shared.Span("ctor", debugStarted);
#endif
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
#if DEBUG_SERVER
        DebugDetailOpenTiming.Shared.At("navigatedTo");
#endif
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
        _contentId = _routeEntry?.SeriesId ?? (e.Parameter as RelatedDetailEntry)?.ContentId
            ?? (e.Parameter as LandingDetailEntry)?.ContentId ?? e.Parameter as string ?? string.Empty;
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
        DebugDetailOpenTiming.Shared.At("loadStart");
#endif
        ErrorPanel.Visibility = Visibility.Collapsed;
        PageScroller.Visibility = Visibility.Visible;
        _playEpisode = null;
        _nextUpPlaybackTargetId = null;
        _nextUpPlaybackDetail = null;
        _nextUpPlaybackLoading = false;
        _playbackLoadVersion++;
        _shownSeason = null;
        _routedEpisode = null;
        _episodeLoadVersion++;
        try
        {
            // Preloaded from Home when the card had focus, so this is usually instant.
            // Cancel this page's wait, not the shared data-only prefetch in DetailFeed.
#if DEBUG_SERVER
            var read = client.Detail.GetAsync(_contentId);
            DebugDetailOpenTiming.Shared.MarkDataStart(preloaded: read.IsCompleted);
            var detail = await read.WaitAsync(_pageCancellation);
            DebugDetailOpenTiming.Shared.MarkDataReady();
#else
            var detail = await client.Detail.GetAsync(_contentId).WaitAsync(_pageCancellation);
#endif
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
                        if (CompactLayout && detail.Type == "episode") _routedEpisode = detail;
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
#if DEBUG_SERVER
            var debugStep = DebugDetailOpenTiming.Shared.Now();
            ShowHero(detail);
            DebugDetailOpenTiming.Shared.Span("showHero", debugStep);
            debugStep = DebugDetailOpenTiming.Shared.Now();
            ShowCast(detail);
            DebugWatchDetailOpen();
            ShowSupportingSections(detail);
            DebugDetailOpenTiming.Shared.Span("sections", debugStep);
#else
            ShowHero(detail);
            ShowCast(detail);
            ShowSupportingSections(detail);
#endif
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
        if (CompactLayout)
        {
            PublishCompactHero(detail);
        }
        else
        {
            _logoGrace.Stop();
            Editorial.SetTitle(detail.Title, detail.Subtitle);
            TitleLogo.Opacity = 0;
            TextTitle.Opacity = detail.LogoUrl is null ? 1 : 0;
            if (detail.LogoUrl is { } logo)
            {
                TitleLogo.Source = Artwork.Load(logo, width: (int)TitleLogo.MaxWidth, height: (int)TitleLogo.MaxHeight,
                    priority: true, owner: _artworkOwner, kind: "logo");
#if DEBUG_SERVER
                DebugDetailOpenTiming.Shared.ArtRequested(logo: true);
#endif
                _logoGrace.Start();
            }

            // Only a series fixes the slots in the default layout.
            Editorial.OverviewButton.Height = detail.IsSeries ? 56 : double.NaN;
            CreditLine.Margin = new Thickness(0, detail.IsSeries ? 13 : 6, 0, 0);
            PlaybackBlock.Margin = new Thickness(0, detail.IsSeries ? 4 : 6, 0, 0);
            ActionsRow.Margin = new Thickness(0, detail.IsSeries ? 13 : 19, 0, 0);
            ShowEditorial(detail, null);
            Editorial.SetCredit(detail.CreditLine);
            SetPageTint(null);
            if (detail.BackdropUrl is { } backdrop)
            {
                _art?.Show(backdrop);
                _ = TintFromAsync(backdrop);
            }
#if DEBUG_SERVER
            DebugDetailOpenTiming.Shared.MarkHero();
#endif
        }

        ShowPlayback();
        // TvItemDetailScreen.kt reserves 170dp so episode labels never shift the round actions.
        if (!UsesLayoutV2) PlayButton.Width = detail.IsSeries ? 170 : double.NaN;
        ShowFlags(detail.Flags);
    }

    internal void OnCompactHeroReady()
    {
        if (ErrorPanel.Visibility == Visibility.Visible) (Frame as PageFrame)?.ClearDetailHero(this);
        else if (_detail is { } detail) PublishCompactHero(detail);
    }

    private void PublishCompactHero(ItemDetail detail)
    {
        // OnNavigatedTo may already have data before PageFrame installs its incoming slot.
        if (!IsLoaded || SharedHero(create: true) is not { } hero) return;
        AttachSynopsis(hero.EditorialBlock, hero);
        var episode = ShowingSeriesOverview ? null : _playEpisode;
        var routedEpisode = episode is null ? _routedEpisode : null;
        UpdateSynopsisReader(detail, episode, routedEpisode);
        hero.ShowDetail(detail, episode, routedEpisode,
            keepLandingArt: (Frame as PageFrame)?.KeepsLandingArt(this) == true);
#if DEBUG_SERVER
        DebugDetailOpenTiming.Shared.MarkHero();
#endif
        RefreshSynopsisFocus();
        hero.ShowPlayback(_compactPlayback);
        UpdateCompactHeroScroll();
    }

    private void UpdateCompactHeroScroll()
    {
        if (!_active) return;
        SharedHero()?.SetScrollOffset(PageScroller.VerticalOffset);
        ActionStatus.Opacity = PageScroller.VerticalOffset == 0 ? 1 : 0;
    }

    /// <summary>
    /// The facts line and synopsis: the title's own, or the focused episode's on a series (air date and
    /// runtime replace the show's facts; the content rating and external ratings stay;
    /// TvDetailMetadata.seriesEpisodeFactsLine).
    /// </summary>
    private void ShowEditorial(ItemDetail detail, EpisodeCard? episode)
    {
        if (CompactLayout)
        {
            var routedEpisode = episode is null ? _routedEpisode : null;
            UpdateSynopsisReader(detail, episode, routedEpisode);
            SharedHero()?.ShowEditorial(detail, episode, routedEpisode);
            RefreshSynopsisFocus();
            return;
        }
        Editorial.SetMetadata(detail.ContentRating, episode?.HeroFacts ?? detail.Facts, detail.Ratings, episode?.HeroTokens ?? detail.SourceTokens);
        UpdateSynopsisReader(detail, episode);
        Editorial.SetOverview(episode is null ? detail.Overview
            : string.IsNullOrWhiteSpace(episode.Overview) ? null : episode.HeroSynopsis);
        RefreshSynopsisFocus();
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

        if (UsesLayoutV2) ShowV2Play(detail);
        else PlayLabel.Text = Core.Detail.PlayLabel.For(detail, _playEpisode);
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
        if (CompactLayout)
        {
            _compactPlayback = values;
            SharedHero()?.ShowPlayback(values);
        }
        else _defaultVideoDetails!.ShowPlayback(values);
        ShowSelectorDescriptions(values);
    }

    private void ShowFlags(ItemFlags flags)
    {
        // Bookmark outline, filled once it's on the watchlist.
        if (UsesLayoutV2)
        {
            if (_v2WatchlistIcon is { } icon) icon.Glyph = flags.InWatchlist ? "\uE73E" : "\uE710";
        }
        else WatchlistIcon.Fill = flags.InWatchlist ? new SolidColorBrush(WatchlistButton.FocusState == FocusState.Unfocused ? Colors.White : Colors.Black) : null;
        AutomationProperties.SetName(WatchlistButton, flags.InWatchlist ? "Remove from watchlist" : "Add to watchlist");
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

    private async Task LoadSeasonsAsync(DetailFeed feed, ItemDetail detail, SeriesDetailEntry? entry, bool? seriesOverview = null)
    {
        // TvItemDetailScreen.kt keeps the series viewport mounted even when the season request
        // fails. Only the title request owns the full-page error panel. The route's entry (a
        // season or an episode) takes the hero once; otherwise a series opens on its overview.
        _seriesOverview = seriesOverview ?? entry is null;
#if DEBUG_SERVER
        var openingFocusGeneration = _focusGeneration;
#endif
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
            var focusEntry = entry?.EpisodeId is not null;
#if DEBUG_SERVER
            focusEntry &= !XamlFocusRouter.Enabled || openingFocusGeneration == _focusGeneration;
#endif
            await SelectTabAsync(selected, preferredEpisodeId: entry?.EpisodeId, focusEntry: focusEntry);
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
#if DEBUG_SERVER
        var requestFocusGeneration = _focusGeneration;
#endif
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
        var views = episodes.Select(episode => new EpisodeView(episode, episode.ContentId == suggested?.ContentId, _artworkOwner,
            EpisodesSectionRail.CardWidth, EpisodesSectionRail.CardHeight, UsesLayoutV2)).ToList();
        var target = focusEdge && views.Count > 0
            ? edge > 0 ? views[0] : views[^1]
            : views.FirstOrDefault(view => view.Episode.ContentId == suggested?.ContentId);
        // TvDetailEpisodeRail.kt hands focus to the replacement target. Keeping the old rail
        // mounted lets the viewer enter it while loading, not only through an edge transition.
        var focusRail = focusEdge || IsWithin(FocusManager.GetFocusedElement() as DependencyObject, Episodes);
#if DEBUG_SERVER
        if (XamlFocusRouter.Enabled)
        {
            focusEntry &= requestFocusGeneration == _focusGeneration;
            if (focusRail && !focusEdge)
                target = RoutedEpisodeReplacement(views) ?? target;
        }
#endif
        _swapping = focusRail;
        _shownSeason = season.Number;
        Episodes.ItemsSource = views;
        if (CompactLayout) _episodesRail.ResetSlotPosition();
        _episodesRail.Remembered = target;
        SetPlayEpisode(target?.Episode);
        _routedEpisode = null;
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
#if DEBUG_SERVER
        var focusGeneration = _focusGeneration;
        bool FocusStillWanted() => !XamlFocusRouter.Enabled || focusGeneration == _focusGeneration;
#endif
        if (_episodesRail.SlotLayout is { } slots)
        {
            // Keep the preferred episode near the middle when there is room, on the same
            // whole-slot grid used by subsequent D-pad moves and the ends of the season.
            var index = Episodes.Items.IndexOf(target);
            var first = center ? index - (slots.VisibleSlots - 1) / 2 : index - slots.VisibleSlots + 1;
            var offset = slots.SnapOffset(Episodes.Items.Count, first * slots.Pitch);
            FocusRetry.Until(Episodes, () =>
            {
                if (version != _episodeLoadVersion || !_active) return true;
#if DEBUG_SERVER
                if (focus && !FocusStillWanted())
                {
                    _episodesRail.ReleaseSlotHold();
                    return true;
                }
#endif
                if (FindChild<ScrollViewer>(Episodes) is not { } scroller
                    || !_episodesRail.TryRestoreSlotOffset(scroller, offset, target, force: false)
                    || !_episodesRail.SlotSettled(target)) return false;
                if (focus && !_episodesRail.FocusItem(target, FocusState.Keyboard, preserveHorizontalOffset: true)) return false;
                _episodesRail.ReleaseSlotHold();
                return true;
            });
            return;
        }

        Episodes.ScrollIntoView(target);
        FocusRetry.Until(Episodes, () =>
        {
            if (version != _episodeLoadVersion)
            {
                return true;
            }

#if DEBUG_SERVER
            if (focus && !FocusStillWanted()) return true;
#endif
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
                ApplySeasonTab(tab, view);
            }
        }
    }

    /// <summary>A tab realized after the selection changed is styled here, as UpdateTabs styles the realized ones.</summary>
    private void OnTabLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton { DataContext: SeasonView view } tab)
        {
            ApplySeasonTab(tab, view);
        }
    }

    /// <summary>
    /// Sets a season tab's label, its layout v2 pill (once) and its checked state. The label is set here, not bound in
    /// XAML: the pill takes over the tab's Content, so nothing else may write that Content.
    /// </summary>
    private void ApplySeasonTab(ToggleButton tab, SeasonView view)
    {
        tab.Content ??= view.Title;
        if (UsesLayoutV2 && tab.Content is string) ConfigureV2SeasonTab(tab, view.Title);
        tab.IsChecked = ReferenceEquals(view, _selectedTab);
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
        Cast.ItemsSource = detail.Cast.Take(24).Select(member => new CastView(member, _artworkOwner, CastSection.CardWidth, CompactLayout)).ToList();
        CastSection.SetLayoutV2ItemCount(Cast.Items.Count);
        if (!UsesLayoutV2) VisualStateManager.GoToState(this, UsesSeriesLayout(detail) ? "SeriesBody" : "LeafBody", useTransitions: false);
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
    /// Centre the body section on entry (TVDetailFocusScroll.swift:76–82). Lateral steps belong to Rail.
    /// </summary>
    private void AnchorSection(FrameworkElement section)
    {
        var top = section.TransformToVisual(PageContent).TransformPoint(new Windows.Foundation.Point(0, 0)).Y;
        ScrollTo(DetailFocusScroll.Target(top, section.ActualHeight, PageScroller.ViewportHeight,
            PageScroller.ScrollableHeight));
    }

    private void OnCardFocus(object sender, RoutedEventArgs e) => ApplyCardFocus(e.OriginalSource as ContentControl, true);

    private void OnCardBlur(object sender, RoutedEventArgs e) => ApplyCardFocus(e.OriginalSource as ContentControl, false);

    private void ApplyCardFocus(ContentControl? item, bool focused)
    {
        if (!focused && item is not null && CardFocus.IsRetained(item)) return;
        if (item?.ContentTemplateRoot is not FrameworkElement root)
        {
            return;
        }

        if (item.Content is TrailerView) CardCaptionScroll.FocusChanged(item, root, focused);
        if (UsesLayoutV2)
        {
            if (item.Content is TrailerView) ApplyTrailerFocus(root, focused);
            else CardFocus.ApplyRingOnly(item, focused);
            if (root.FindName("ExploreAll") is Control surface)
                VisualStateManager.GoToState(surface, focused ? "Focused" : "Resting", false);
            return;
        }

        if (item.Content is EpisodeView)
        {
            CardFocus.Apply(item, focused);
        }
        else if (item.Content is TrailerView)
        {
            ApplyTrailerFocus(root, focused);
        }
        else if (item.Content is CollectionExploreAllView)
        {
            // SectionExploreAllCard.swift:39 uses the shared poster lift.
            CardFocus.Apply(item, focused);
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

    private void OnMoreClick(object sender, RoutedEventArgs e) => ShowMoreMenu();

    private void ShowMoreMenu(Controls.DetailMoreAction? preferred = null)
    {
        if (_detail is not { } detail || MorePopover.IsOpen || SelectorMenu.IsOpen)
        {
            return;
        }

        var season = _selectedTab?.Season;
        var showSeasonWatched = detail.IsSeries && !ShowingSeriesOverview && season is { EpisodeCount: > 0, ContentId.Length: > 0 };
        var showSeriesInfo = detail.IsSeries && !ShowingSeriesOverview;
        var hasSeries = detail.Type is "episode" or "season" && !string.IsNullOrWhiteSpace(detail.SeriesId);
        var showGoToSeason = hasSeries && detail.Type == "episode" && detail.SeasonNumber is > 0;
        var state = new Controls.DetailMoreState(
            ShowSeriesInfo: showSeriesInfo,
            IsFavorite: detail.Flags.IsFavorite,
            WatchedLabel: DetailActions.WatchedLabel(detail.Type, detail.Flags.Played),
            IsWatched: detail.Flags.Played,
            ShowSeasonWatched: showSeasonWatched,
            SeasonWatchedLabel: season is null ? string.Empty : $"Mark {season.Title} {(season.Played ? "Unwatched" : "Watched")}",
            IsSeasonWatched: season?.Played == true,
            ShowGoToSeason: showGoToSeason,
            GoToSeasonLabel: $"Go to Season {detail.SeasonNumber}",
            ShowGoToSeries: hasSeries);
        _lastFocused = MoreButton;
        PageScroller.IsEnabled = false;
        if (UsesLayoutV2) MorePopover.ShowV2(state, MoreButton, V2PlaybackActions(), preferred);
        else MorePopover.Show(state, MoreButton);
    }

    private void OnMoreActionSelected(Controls.DetailMoreAction action)
    {
        HideMorePopover(restoreFocus: action is not (Controls.DetailMoreAction.GoToSeason or Controls.DetailMoreAction.GoToSeries
            or Controls.DetailMoreAction.Quality or Controls.DetailMoreAction.Audio
            or Controls.DetailMoreAction.Subtitles or Controls.DetailMoreAction.Edition));
        switch (action)
        {
            case Controls.DetailMoreAction.Quality:
                OpenSelectorMenu(PlaybackSelectorKind.Version, MoreButton, "Quality", action);
                break;
            case Controls.DetailMoreAction.Audio:
                OpenSelectorMenu(PlaybackSelectorKind.Audio, MoreButton, "Audio", action);
                break;
            case Controls.DetailMoreAction.Subtitles:
                OpenSelectorMenu(PlaybackSelectorKind.Subtitles, MoreButton, "Subtitles", action);
                break;
            case Controls.DetailMoreAction.Edition:
                OpenSelectorMenu(PlaybackSelectorKind.Edition, MoreButton, "Edition", action);
                break;
            case Controls.DetailMoreAction.ShowSeriesInfo:
                _ = ShowSeriesInfoAsync();
                break;
            case Controls.DetailMoreAction.ToggleFavorite:
                _ = ToggleAsync(flags => flags with { IsFavorite = !flags.IsFavorite }, (feed, id, flags) => feed.SetFavoriteAsync(id, flags.IsFavorite));
                break;
            case Controls.DetailMoreAction.ToggleWatched:
                _ = ToggleAsync(flags => flags with { Played = !flags.Played }, (feed, id, flags) => feed.SetPlayedAsync(id, flags.Played), refreshWatched: true);
                break;
            case Controls.DetailMoreAction.ToggleSeasonWatched:
                _ = ToggleSeasonWatchedAsync();
                break;
            case Controls.DetailMoreAction.GoToSeason:
                if (_detail is { SeriesId: { } seasonSeriesId, SeasonNumber: { } season })
                {
                    Frame.Navigate(typeof(DetailPage), new SeriesDetailEntry(seasonSeriesId, season, null));
                }
                break;
            case Controls.DetailMoreAction.GoToSeries:
                if (_detail?.SeriesId is { } seriesId)
                {
                    Frame.Navigate(typeof(DetailPage), seriesId);
                }
                break;
        }
    }

    /// <summary>More > Show Series Info: the hero returns to the series and its suggested episode.</summary>
    private async Task ShowSeriesInfoAsync()
    {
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

    private void HideMorePopover(bool restoreFocus)
    {
        MorePopover.Hide();
        PageScroller.IsEnabled = !SelectorMenu.IsOpen;
        if (restoreFocus)
        {
            FocusRetry.Until(Actions, () => !_active || MorePopover.IsOpen || FocusAction(MoreButton));
        }
    }

    public bool OnBack()
    {
        if (SynopsisReader.Dismiss()) return true;
        if (SelectorMenu.IsOpen)
        {
            DismissSelectorMenu();
            return true;
        }

        return MorePopover.Dismiss();
    }

    public void RestoreFocus() => RestoreSectionFocus();

    private async void OnWatchlistClick(object sender, RoutedEventArgs e) =>
        await ToggleAsync(flags => flags with { InWatchlist = !flags.InWatchlist }, (feed, id, flags) => feed.SetWatchlistAsync(id, flags.InWatchlist));

    private async Task ToggleSeasonWatchedAsync()
    {
        var season = _selectedTab?.Season;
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

    private void ShowError(string message)
    {
        if (CompactLayout)
        {
            AttachSynopsis(null);
            (Frame as PageFrame)?.ClearDetailHero(this);
        }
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
