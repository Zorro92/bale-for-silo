using System.Globalization;
using Bale.Core.Api.Models;

namespace Bale.Core.Browse;

internal static class CardOverlayValues
{
    internal static IReadOnlyDictionary<string, CardOverlayValue> FromCatalog(CatalogItem item)
    {
        var result = new Dictionary<string, CardOverlayValue>(StringComparer.Ordinal);
        void Add(string id, string? label, string? key = null, string? accent = null)
        {
            if (!string.IsNullOrWhiteSpace(label)) result.Add(id, new(label, key, Accent: accent));
        }

        void Rating(string id, string mark, double? value, bool percent = false)
        {
            if (value is not { } rating || rating <= 0 || rating > (percent ? 100 : 10)) return;
            var score = rating.ToString(percent ? "0" : "0.0", CultureInfo.InvariantCulture) + (percent ? "%" : "");
            result.Add(id, new($"{mark} {score}", SourceMark: mark, Score: score));
        }

        var overlay = item.OverlaySummary;
        var resolution = BrowseFeed.PrettyResolution(overlay?.Resolution);
        var hdr = overlay?.Hdr;
        var suffix = string.IsNullOrEmpty(hdr) ? null : hdr.Contains("DV", StringComparison.Ordinal) ? "DV"
            : hdr.Contains("HDR10+", StringComparison.Ordinal) ? "HDR10+" : "HDR";
        Add("resolution", resolution, overlay?.Resolution);
        Add("hdr", hdr, hdr);
        if (resolution is not null) Add("resolution_hdr", Join(resolution, suffix), Join(overlay?.Resolution, hdr));
        Add("resolution_hdr_audio", Join(resolution, suffix, overlay?.Audio), Join(overlay?.Resolution, hdr, overlay?.Audio));
        Add("audio", overlay?.Audio, overlay?.Audio);
        Add("audio_channels", overlay?.AudioChannels, overlay?.AudioChannels);
        Add("video_codec", overlay?.VideoCodec, overlay?.VideoCodec);
        Add("container", overlay?.Container, overlay?.Container);
        Add("aspect_ratio", overlay?.AspectRatio, overlay?.AspectRatio);
        Add("release_type", overlay?.ReleaseType, overlay?.ReleaseType);
        Add("edition", overlay?.Edition, overlay?.Edition);
        if (overlay?.MultiAudio == true) Add("multi_audio", "Multi Audio");
        if (overlay?.MultiSub == true) Add("multi_sub", "Multi Subs");
        Rating("rating_imdb", "IMDb", item.RatingImdb);
        Rating("rating_tmdb", "TMDB", item.RatingTmdb);
        Rating("rating_rt", "RT", item.RatingRtCritic, percent: true);
        Rating("rating_rt_audience", "RT Audience", item.RatingRtAudience, percent: true);
        Add("content_rating", item.ContentRating, item.ContentRating);
        if (item.AdvisoryAge is > 0 and var age) Add("advisory_age", $"{age}+");
        if (item.Year is > 0 and var year) Add("year", year.ToString(CultureInfo.InvariantCulture));
        Add("runtime", BrowseFeed.Runtime(item.Runtime));
        Add("original_language", LanguageName(item.OriginalLanguage), item.OriginalLanguage);
        var studio = First(item.Studios);
        var network = First(item.Networks);
        Add("studio", studio, studio);
        Add("network", network, network);
        var status = item.ShowStatus?.ToLowerInvariant() switch
        {
            "returning" or "returning series" or "continuing" or "in_production" or "in production" => "Returning",
            "ended" => "Ended", "cancelled" or "canceled" => "Cancelled", "upcoming" or "planned" => "Upcoming",
            _ => item.ShowStatus,
        };
        Add("show_status", status, status);
        if (item.Availability is { Have: { } have, Total: > 0 and var total })
            Add("availability", have >= total ? "Complete" : $"{have}/{total}", accent: have >= total ? "#21c452" : "#f59e0b");

        return result;
    }

    private static string Join(params string?[] parts) => string.Join(' ', parts.Where(part => !string.IsNullOrEmpty(part)));
    private static string? First(IEnumerable<string>? values) =>
        values?.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim();

    private static string? LanguageName(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        try { return CultureInfo.GetCultureInfo(code).DisplayName; }
        catch (CultureNotFoundException) { return code; }
    }
}
