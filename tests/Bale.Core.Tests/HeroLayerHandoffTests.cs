using Bale.Core.Detail;

namespace Bale.Core.Tests;

public class HeroLayerHandoffTests
{
    [Theory]
    [InlineData("episode-1", "episode-1", true, true)]
    [InlineData("episode-1", "series-1", true, false)]
    [InlineData("episode-1", "episode-2", true, false)]
    [InlineData("movie-1", "movie-1", false, false)]
    [InlineData(null, "movie-1", true, false)]
    [InlineData("", "", true, false)]
    public void OnlyTheVisibleLandingItemsOwnRouteCanReuseArt(string? visible, string route, bool fromLanding, bool expected)
    {
        Assert.Equal(expected, HeroLayerHandoff.CanReuse(visible, route, fromLanding));
    }
}
