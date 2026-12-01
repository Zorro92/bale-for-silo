using System.ComponentModel;
using Bale.Core.Detail;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media.Imaging;

namespace Bale.Xbox.Views;

/// <summary>
/// The Explore all card that ends a title page's collection preview and opens the collection (TvItemCollectionsRow.kt,
/// SectionExploreAllCard.swift:39): the preview's poster bounds, no caption, no card menu.
/// </summary>
public sealed partial class CollectionExploreAllView : ExploreAllView
{
    public CollectionExploreAllView(double width, double height)
    {
        Width = width;
        Height = height;
    }

    public override string Key => ItemCollectionsRow.ExploreAllKey;
}

/// <summary>An episode card on the series page (TvDetailEpisodeRail, series geometry): 180x101 still, "S01E02 · Title", date and runtime.</summary>
public sealed partial class EpisodeView : INotifyPropertyChanged
{
    public const double StillWidth = 180;
    public const double StillHeight = 101;

    public EpisodeView(EpisodeCard episode, bool isCurrent) : this(episode, isCurrent, null) { }

    internal EpisodeView(EpisodeCard episode, bool isCurrent, Services.UiResourceOwner? owner)
    {
#if DEBUG_SERVER
        if (owner is not null) Services.DebugUiMemory.State.Track(this, Services.DebugUiObjectKind.DetailModel);
#endif
        Episode = episode;
        CurrentVisibility = isCurrent ? Visibility.Visible : Visibility.Collapsed;
        if (episode.StillUrl is not null)
        {
            Still = Services.Artwork.Load(episode.StillUrl, width: (int)StillWidth, owner: owner);
        }
    }

    public EpisodeCard Episode { get; private set; }

    public void Update(EpisodeCard episode)
    {
        Episode = episode;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    public string Caption => Episode.Caption;

    public string CaptionMeta => Episode.CaptionMeta;

    /// <summary>The active Play target retains its 2px border after focus leaves the rail (TvDetailEpisodeRail.kt).</summary>
    public Visibility CurrentVisibility { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void SetCurrent(bool current)
    {
        var visibility = current ? Visibility.Visible : Visibility.Collapsed;
        if (CurrentVisibility != visibility)
        {
            CurrentVisibility = visibility;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentVisibility)));
        }
    }

    public BitmapImage? Still { get; }

    public Visibility ProgressVisibility => Episode.Progress is > 0 ? Visibility.Visible : Visibility.Collapsed;

    // The keyline bar is inset 10 on each side (SkylineWatchProgressStyle).
    public double ProgressFillWidth => Math.Max(0, (StillWidth - 20) * Math.Clamp(Episode.Progress ?? 0, 0, 1));

    public Visibility WatchedVisibility => Episode.Played ? Visibility.Visible : Visibility.Collapsed;
}

/// <summary>A cast member (TvCastCrewSection): 100 px round photo, name, role.</summary>
public sealed partial class CastView
{
    public CastView(CastMember member) : this(member, null) { }

    internal CastView(CastMember member, Services.UiResourceOwner? owner)
    {
#if DEBUG_SERVER
        if (owner is not null) Services.DebugUiMemory.State.Track(this, Services.DebugUiObjectKind.DetailModel);
#endif
        Member = member;
        PlaceholderVisibility = member.PhotoUrl is null ? Visibility.Visible : Visibility.Collapsed;
        if (member.PhotoUrl is not null)
        {
            Photo = Services.Artwork.Load(member.PhotoUrl, width: 100, owner: owner);
        }
    }

    public CastMember Member { get; }

    public string Name => Member.Name;

    public string Role => Member.Role ?? string.Empty;

    public Visibility RoleVisibility => string.IsNullOrWhiteSpace(Member.Role) ? Visibility.Collapsed : Visibility.Visible;

    public BitmapImage? Photo { get; }

    public Visibility PlaceholderVisibility { get; }
}

/// <summary>A local extra or supported remote trailer (TvDetailTrailersSection).</summary>
public sealed partial class TrailerView
{
    public TrailerView(TrailerCard card) : this(card, null) { }

    internal TrailerView(TrailerCard card, Services.UiResourceOwner? owner)
    {
#if DEBUG_SERVER
        if (owner is not null) Services.DebugUiMemory.State.Track(this, Services.DebugUiObjectKind.DetailModel);
#endif
        Card = card;
        Thumbnail = card.ThumbnailUrl is { } url ? Services.Artwork.Load(url, width: 235, owner: owner) : null;
    }

    public TrailerCard Card { get; }
    public string Title => Card.Title;
    public string Secondary => Card.Secondary ?? string.Empty;
    public BitmapImage? Thumbnail { get; }
    public Visibility PlaceholderVisibility => Thumbnail is null ? Visibility.Visible : Visibility.Collapsed;
    public Visibility SecondaryVisibility => Card.Secondary is null ? Visibility.Collapsed : Visibility.Visible;
}

public sealed partial class DetailFactView(DetailFact fact, int index)
{
    public string Label => fact.Label.ToUpperInvariant();
    public string Value => fact.Value;
    public Visibility DividerVisibility => index == 0 ? Visibility.Collapsed : Visibility.Visible;
}

/// <summary>A selector row preserves its catalog identity while subtitle rows are sorted for display.</summary>
public sealed partial class PlaybackOptionView(PlaybackSelectorOption option, int index)
{
    public PlaybackSelectorOption Option { get; } = option;
    public int Index { get; } = index;
    public Visibility CheckVisibility => Option.IsSelected ? Visibility.Visible : Visibility.Collapsed;
    public Visibility DetailVisibility => string.IsNullOrWhiteSpace(Option.Detail) ? Visibility.Collapsed : Visibility.Visible;
    public string AutomationName => string.IsNullOrWhiteSpace(Option.Detail) ? Option.Title : Option.Title + ", " + Option.Detail;
}

/// <summary>A tab in the series mode row: "Show" (no season), then each season (TvSeriesModePicker).</summary>
public sealed partial class SeasonView
{
    public SeasonView(SeasonChoice? season) => Season = season;

    /// <summary>
    /// Always set: the season row lists seasons only, and More > Show Series Info replaced the
    /// former Show tab (TvSeasonPicker.kt). Nullable for the empty-row case.
    /// </summary>
    public SeasonChoice? Season { get; private set; }

    public string Title => Season?.Title ?? string.Empty;

    /// <summary>A re-read of the same season (its watched state changed); the tab's title is unchanged.</summary>
    public void Refresh(SeasonChoice season)
    {
        if (Season?.Number == season.Number) Season = season;
    }
}
