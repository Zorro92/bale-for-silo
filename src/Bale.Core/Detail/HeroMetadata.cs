using System.Globalization;
using Bale.Core.Api.Models;
using Bale.Core.Browse;

namespace Bale.Core.Detail;

/// <summary>
/// The compact hero's metadata line (TVDetailHero.factsRow): the outlined content rating, then the
/// <paramref name="Leading"/> facts (year, runtime or season count, or air date), the TMDB score and the
/// <paramref name="Trailing"/> type and genres (or season, episode and genre), dot-separated.
/// </summary>
public sealed record HeroMetadata(
    string? ContentRating, IReadOnlyList<string> Leading, DisplayRating? Tmdb, IReadOnlyList<string> Trailing)
{
    /// <summary>The line after the rating badge, as read.</summary>
    public string Text
    {
        get
        {
            var parts = new List<string>(Leading);
            if (Tmdb is not null) parts.Add($"TMDB {Tmdb.Display}");
            parts.AddRange(Trailing);
            return string.Join(" · ", parts);
        }
    }

    public bool Equals(HeroMetadata? other) => other is not null && ContentRating == other.ContentRating && Tmdb == other.Tmdb
        && Leading.SequenceEqual(other.Leading) && Trailing.SequenceEqual(other.Trailing);

    public override int GetHashCode() => HashCode.Combine(ContentRating, Tmdb, Text);

    public override string ToString() => ContentRating is null ? Text : $"[{ContentRating}] {Text}";

    internal static HeroMetadata FromCard(CatalogItem item) =>
        Format(item.ContentRating, Facts(item.Type, item.Year, BrowseFeed.LengthMinutes(item.Runtime, item.DurationSeconds)),
            DetailFeed.OutOfTen("tmdb", "TMDB", item.RatingTmdb),
            SourceTokens(item.Type, item.Genres, item.SeasonNumber, item.EpisodeNumber));

    public static HeroMetadata FromDetail(ItemDetail detail, EpisodeCard? episode = null) =>
        Format(detail.ContentRating, episode?.HeroFacts ?? detail.Facts,
            detail.Ratings.FirstOrDefault(rating => string.Equals(rating.Source, "tmdb", StringComparison.OrdinalIgnoreCase)),
            episode?.HeroTokens ?? detail.SourceTokens);

    private static HeroMetadata Format(string? rating, IReadOnlyList<string> facts, DisplayRating? tmdb, IReadOnlyList<string> tokens) =>
        new(string.IsNullOrWhiteSpace(rating) ? null : rating.Trim().ToUpperInvariant(), facts, tmdb, tokens);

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
