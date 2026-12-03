using Bale.Core.Browse;
using Bale.Core.Detail;

namespace Bale.Core.Tests;

public class SynopsisReaderContentTests
{
    private static readonly MediaCard Card = new(
        "1", "movie", "Title", null, null, null, null, "Card overview.\nSecond paragraph.", null, null, null, null, null,
        [], null, null, null)
    {
        CompactMetadata = new("PG", ["2026", "90 min"], null, ["Movie"]),
    };

    private static readonly ItemDetail Detail = new(
        "1", "movie", "Title", null, null, null, " Tagline ", "Detail overview.", ["Movie"], "PG",
        ["2026", "90 min"], [], null, [], null, "1", null, null, new(false, false, false), []);

    [Fact]
    public void CardReaderUsesExistingEditorialAndAddsTheTagline()
    {
        Assert.Equal(new("Title", "PG · 2026 · 90 min · Movie", "Tagline", "Card overview.\nSecond paragraph."),
            SynopsisReaderContent.FromCard(Card, Detail));
    }

    [Fact]
    public void CardReaderFillsMissingOverviewAndFactsFromDetail()
    {
        var card = Card with { Overview = " ", CompactMetadata = null };
        Assert.Equal(SynopsisReaderContent.FromDetail(Detail), SynopsisReaderContent.FromCard(card, Detail));
        Assert.Equal(new("Title", null, null, null), SynopsisReaderContent.FromCard(card));
    }

    [Fact]
    public void EpisodeReaderUsesTheEpisodeTitleAndNeverBorrowsASeriesTagline()
    {
        var series = Detail with { Type = "series", Title = "Series" };
        var episode = Detail with { Type = "episode", Title = "Series", Subtitle = "Episode", Tagline = null };
        var card = Card with { Type = "episode", Title = "Series", EpisodeTitle = "Episode", Overview = "Episode overview." };
        var fromCard = SynopsisReaderContent.FromCard(card, episode);
        Assert.Equal("Episode", fromCard.Title);
        Assert.Equal("Episode overview.", fromCard.Synopsis);

        var fromDetail = SynopsisReaderContent.FromDetail(series, routedEpisode: episode);
        Assert.Equal("Episode", fromDetail.Title);
        Assert.Null(fromDetail.Tagline);
        Assert.Equal(episode.Overview, fromDetail.Synopsis);
    }
}
