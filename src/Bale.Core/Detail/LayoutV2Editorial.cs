using Bale.Core.Api.Models;

namespace Bale.Core.Detail;

public readonly record struct ResumePresentation(string? Remaining, double Fraction);

/// <summary>Plain-text presentation for the token-based hero.</summary>
public static class LayoutV2Editorial
{
    public static string Metadata(HeroMetadata? metadata) => metadata is null ? string.Empty : Join(
        [.. metadata.Leading, metadata.ContentRating, .. metadata.Trailing.Skip(1),
            metadata.Tmdb is { } rating ? $"★ {rating.Display}" : null]);

    public static string Details(string? credit, PlaybackSummaryValues summary, string? quality) => Join(
        credit,
        summary.Audio is { } audio ? WithoutAuto(audio) : null,
        summary.Subtitles is { } subtitles ? "Subtitles " + WithoutAuto(subtitles) : null,
        quality);

    public static string? Quality(FileVersion? version)
    {
        if (version is null) return null;
        var height = version.VideoTracks?.FirstOrDefault(track => track.Height is > 0)?.Height
            ?? PlaybackFormatting.ResolutionRank(version.Resolution);
        return height switch { >= 2160 => "4K", >= 720 => "HD", > 0 => "SD", _ => null };
    }

    public static ResumePresentation Resume(double? position, double? duration)
    {
        if (position is not (> 0 and var elapsed) || duration is not (> 0 and var total)
            || !double.IsFinite(elapsed) || !double.IsFinite(total) || elapsed >= total)
            return default;
        return new($"{Math.Max(1, Math.Ceiling((total - elapsed) / 60))} min left", elapsed / total);
    }

    public static string Join(params string?[] parts) => string.Join(" · ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));

    private static string WithoutAuto(string value) => value.StartsWith("Auto · ", StringComparison.Ordinal) ? value[7..] : value;
}
