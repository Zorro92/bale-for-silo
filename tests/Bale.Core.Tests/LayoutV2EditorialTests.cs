using Bale.Core.Api.Models;
using Bale.Core.Detail;

namespace Bale.Core.Tests;

public sealed class LayoutV2EditorialTests
{
    [Fact]
    public void HeroMetadataPutsRatingAndGenresBeforeTheScore()
    {
        var facts = new HeroMetadata("PG", ["2024", "1h 30m"], new DisplayRating("tmdb", "TMDB", "7.2"),
            ["Movie", "Genre A", "Genre B"]);
        Assert.Equal("2024 · 1h 30m · PG · Genre A · Genre B · ★ 7.2", LayoutV2Editorial.Metadata(facts));
        Assert.Equal(string.Empty, LayoutV2Editorial.Metadata(null));
    }

    [Fact]
    public void DetailsUsesResolvedTrackLabelsAndQuality()
    {
        var summary = new PlaybackSummaryValues("Auto · 1080P", "Auto · English 5.1", "Off");
        Assert.Equal("Directed by … · English 5.1 · Subtitles Off · HD", LayoutV2Editorial.Details("Directed by …", summary, "HD"));
        Assert.Equal("4K", LayoutV2Editorial.Quality(new FileVersion { Resolution = "2160p" }));
        Assert.Equal("HD", LayoutV2Editorial.Quality(new FileVersion { VideoTracks = [new VideoTrack { Height = 1080 }] }));
        Assert.Equal("SD", LayoutV2Editorial.Quality(new FileVersion { Resolution = "480p" }));
        Assert.Null(LayoutV2Editorial.Quality(null));
    }

    [Fact]
    public void ResumeUsesRemainingTimeAndAnInRangeFraction()
    {
        Assert.Equal(new ResumePresentation("2 min left", 0.75), LayoutV2Editorial.Resume(240, 320));
        Assert.Equal(default, LayoutV2Editorial.Resume(10, null));
        Assert.Equal(default, LayoutV2Editorial.Resume(30, 20));
        Assert.Equal(default, LayoutV2Editorial.Resume(double.NaN, 30));
    }
}
