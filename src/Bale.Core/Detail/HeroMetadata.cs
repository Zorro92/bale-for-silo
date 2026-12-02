using System.Globalization;
using Bale.Core.Api.Models;
using Bale.Core.Browse;

namespace Bale.Core.Detail;

/// <summary>The compact hero's outlined content rating and the single line that follows it.</summary>
public sealed record HeroMetadata(string? ContentRating, string Text)
{
    internal static HeroMetadata FromCard(CatalogItem item) =>
        Format(item.ContentRating, Facts(item.Type, item.Year, BrowseFeed.LengthMinutes(item.Runtime, item.DurationSeconds)),
            DetailFeed.OutOfTen("tmdb", "TMDB", item.RatingTmdb),
            SourceTokens(item.Type, item.Genres, item.SeasonNumber, item.EpisodeNumber));

    public static HeroMetadata FromDetail(ItemDetail detail, EpisodeCard? episode = null) =>
        Format(detail.ContentRating, episode?.HeroFacts ?? detail.Facts,
            detail.Ratings.FirstOrDefault(rating => string.Equals(rating.Source, "tmdb", StringComparison.OrdinalIgnoreCase)),
            episode?.HeroTokens ?? detail.SourceTokens);

    private static HeroMetadata Format(string? rating, IReadOnlyList<string> facts, DisplayRating? tmdb, IReadOnlyList<string> tokens)
    {
        var parts = new List<string>(facts);
        if (tmdb is not null) parts.Add($"TMDB {tmdb.Display}");
        parts.AddRange(tokens);
        return new HeroMetadata(
            string.IsNullOrWhiteSpace(rating) ? null : rating.Trim().ToUpperInvariant(),
            string.Join(" · ", parts));
    }

    /// <summary>TVDetailHero.sourceTokens: type and up to two genres, or season, episode and one genre.</summary>
    internal static IReadOnlyList<string> SourceTokens(string? type, IEnumerable<string>? genres, long? season, long? episode)
    {
        var usableGenres = (genres ?? []).Where(genre => !string.IsNullOrWhiteSpace(genre));
        if (type == "episode")
            return EpisodeTokens(season, episode, usableGenres.FirstOrDefault());

        var label = type switch
        {
            "series" => "TV Show",
            "movie" => "Movie",
            _ => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(type ?? string.Empty),
        };
        return string.IsNullOrWhiteSpace(label) ? usableGenres.Take(2).ToList() : [label, .. usableGenres.Take(2)];
    }

    internal static IReadOnlyList<string> EpisodeTokens(long? season, long? episode, string? genre = null) => new[]
    {
        season is null ? null : season == 0 ? "Specials" : $"Season {season}",
        episode is > 0 ? $"Episode {episode}" : null,
        genre,
    }.OfType<string>().ToList();

    /// <summary>TVDetailHero: release year and length, with the season count used for series.</summary>
    internal static IReadOnlyList<string> Facts(string? type, long? year, long? runtime, long? seasons = null)
    {
        var facts = new List<string>();
        if (year is > 0) facts.Add(year.Value.ToString(CultureInfo.InvariantCulture));
        if (type == "series")
        {
            if (seasons is > 0 and var count) facts.Add($"{count} Season{(count == 1 ? string.Empty : "s")}");
        }
        else if (BrowseFeed.Runtime(runtime) is { } length)
        {
            facts.Add(length);
        }

        return facts;
    }
}
