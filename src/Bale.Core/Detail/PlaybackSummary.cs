using Bale.Core.Api.Models;

namespace Bale.Core.Detail;

/// <summary>The three values in TvDetailPlaybackSelectionSummary; null renders a skeleton, not an empty label.</summary>
public sealed record PlaybackSummaryValues(string? Version, string? Audio, string? Subtitles)
{
    public static PlaybackSummaryValues Empty { get; } = new(null, null, null);

    // The details line's parts for the selection (DetailsLine); null when the page doesn't know one.
    internal string? EditorialAudio { get; init; }
    internal string? EditorialSubtitles { get; init; }
    internal string? EditorialQuality { get; init; }

    public static PlaybackSummaryValues For(ItemDetail? playbackDetail, string? selectedFileId = null,
        int? selectedAudioTrackIndex = null, int? selectedSubtitleTrackIndex = null, string? preferredQuality = null,
        bool automaticAudioResolutionKnown = false, int? automaticAudioTrackOrdinal = null,
        SubtitleAutoContext? subtitleAutoContext = null, string? selectedEditionId = null)
    {
        if (playbackDetail is null) return Empty;
        selectedFileId = playbackDetail.Versions.Any(version => version.FileId == selectedFileId) ? selectedFileId : null;
        var version = PlaybackFormatting.SelectDisplayVersion(playbackDetail, selectedFileId, selectedEditionId, preferredQuality);
        if (version is null) return Empty;
        var compact = PlaybackFormatting.VersionCompactLabel(version);
        var versionValue = selectedFileId is null && compact != "Auto" ? "Auto · " + compact : compact;
        // TvItemDetailScreen.kt passes automaticAudioOrdinal after server/pending-choice resolution.
        // Do not replace it with the stale effective index that a pending pick/reset just overlaid.
        string? editorialAudio = null;
        var audioValue = selectedAudioTrackIndex is null && !automaticAudioResolutionKnown ? "Auto"
            : PlaybackFormatting.AudioValueLabel(version, selectedAudioTrackIndex, automaticAudioTrackOrdinal, out editorialAudio)
                .Replace("Auto: ", "Auto · ");
        var context = AutoContext(playbackDetail, version, selectedAudioTrackIndex, automaticAudioResolutionKnown,
            automaticAudioTrackOrdinal, subtitleAutoContext);
        var subtitleValue = PlaybackFormatting.SubtitleValueLabel(version, selectedSubtitleTrackIndex, context, out var editorialSubtitles)
            .Replace("Auto - ", "Auto · ");
        return new PlaybackSummaryValues(versionValue, audioValue, subtitleValue)
        {
            EditorialAudio = NonBlank(editorialAudio),
            EditorialSubtitles = NonBlank(editorialSubtitles),
            EditorialQuality = LayoutV2Editorial.Quality(version),
        };
    }

    /// <summary>
    /// TvItemDetailScreen.kt's subtitleLaunchSelection: exactly what the Subtitles value is showing, built
    /// from the same version and Auto context, ready for the start request. A V3 start without a subtitle
    /// index means Off, so Auto must send its own preview (or -1 for "Auto · None"). Null only when the
    /// value cannot say yet (unknown audio resolution or no version).
    /// </summary>
    public static int? SubtitleLaunchIndex(ItemDetail? playbackDetail, string? selectedFileId = null,
        int? selectedAudioTrackIndex = null, int? selectedSubtitleTrackIndex = null, string? preferredQuality = null,
        bool automaticAudioResolutionKnown = false, int? automaticAudioTrackOrdinal = null,
        SubtitleAutoContext? subtitleAutoContext = null, string? selectedEditionId = null)
    {
        if (selectedSubtitleTrackIndex is not null) return selectedSubtitleTrackIndex;
        if (playbackDetail is null) return null;
        selectedFileId = playbackDetail.Versions.Any(version => version.FileId == selectedFileId) ? selectedFileId : null;
        var version = PlaybackFormatting.SelectDisplayVersion(playbackDetail, selectedFileId, selectedEditionId, preferredQuality);
        if (version is null) return null;
        return PlaybackFormatting.SubtitleLaunchIndex(version, AutoContext(playbackDetail, version, selectedAudioTrackIndex,
            automaticAudioResolutionKnown, automaticAudioTrackOrdinal, subtitleAutoContext));
    }

    private static SubtitleAutoContext? AutoContext(ItemDetail playbackDetail, FileVersion version, int? selectedAudioTrackIndex,
        bool automaticAudioResolutionKnown, int? automaticAudioTrackOrdinal, SubtitleAutoContext? subtitleAutoContext) =>
        selectedAudioTrackIndex is null && !automaticAudioResolutionKnown ? null : new SubtitleAutoContext(
            NonBlank(playbackDetail.EffectiveSubtitleLanguage) ?? subtitleAutoContext?.PreferredLanguage,
            NonBlank(playbackDetail.EffectiveSubtitleMode) ?? subtitleAutoContext?.Mode,
            playbackDetail.EffectiveShowForcedSubtitles ?? subtitleAutoContext?.ShowForced ?? false,
            PlaybackFormatting.ResolvedAudioLanguage(version, selectedAudioTrackIndex, automaticAudioTrackOrdinal),
            playbackDetail.EffectiveSubtitleTrackSignature ?? subtitleAutoContext?.TrackSignature);

    private static string? NonBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}

/// <summary>
/// Presentation retention from TvItemDetailScreen.kt. Series/seasons use only the identity-checked
/// Play episode's detail; the last settled values remain visible while that target or its rail loads.
/// </summary>
public sealed class PlaybackSummaryState
{
    private string? _contentId;
    private PlaybackSummaryValues? _previous;

    public PlaybackSummaryValues Update(ItemDetail detail, string? nextUpTargetId = null,
        ItemDetail? nextUpPlaybackDetail = null, bool transitioning = false,
        string? selectedFileId = null, int? selectedAudioTrackIndex = null, int? selectedSubtitleTrackIndex = null,
        bool automaticAudioResolutionKnown = false, int? automaticAudioTrackOrdinal = null,
        SubtitleAutoContext? subtitleAutoContext = null, string? selectedEditionId = null)
    {
        if (_contentId != detail.ContentId)
        {
            _contentId = detail.ContentId;
            _previous = null;
        }

        var playbackDetail = detail.PlaysEpisodes
            ? nextUpTargetId is not null && nextUpPlaybackDetail?.ContentId == nextUpTargetId ? nextUpPlaybackDetail : null
            : detail;
        var resolved = PlaybackSummaryValues.For(playbackDetail, selectedFileId, selectedAudioTrackIndex, selectedSubtitleTrackIndex,
            automaticAudioResolutionKnown: automaticAudioResolutionKnown, automaticAudioTrackOrdinal: automaticAudioTrackOrdinal,
            subtitleAutoContext: subtitleAutoContext, selectedEditionId: selectedEditionId);
        if (detail.PlaysEpisodes && transitioning) return _previous ?? resolved;
        _previous = resolved;
        return resolved;
    }
}
