using Bale.Core.Browse;

namespace Bale.Core.Tests;

public sealed class DecodedArtworkCacheTests
{
    [Fact]
    public void TransferRefreshesRecencyAndEvictsTheOldestParkedImage()
    {
        var released = new List<string>();
        var cache = new DecodedArtworkCache<int, string>(8, released.Add);
        Assert.True(cache.Park(1, "one", 4));
        Assert.True(cache.Park(2, "two", 4));
        Assert.True(cache.TryTake(1, out var one));
        Assert.Equal(4, cache.Bytes);
        Assert.True(cache.Park(1, one!, 4));
        Assert.True(cache.Park(3, "three", 4));
        Assert.Equal(["two"], released);
        Assert.False(cache.TryTake(2, out _));
        Assert.Equal(8, cache.Bytes);

        cache.Clear();
        Assert.Equal(["two", "one", "three"], released);
        Assert.Equal(0, cache.Bytes);
    }

    [Fact]
    public void ChargesTwoAlignedCopiesAndRejectsOversizeOrUnknownImages()
    {
        Assert.Equal(2 * 64 * 1024, DecodedArtworkCache<int, string>.CardCost(128));
        Assert.Equal(8 * 1024 * 1024, DecodedArtworkCache<int, string>.CardCost(4 * 1024 * 1024));
        Assert.Equal(8 * 1024 * 1024 + 2 * 64 * 1024,
            DecodedArtworkCache<int, string>.CardCost(4 * 1024 * 1024 + 1));
        var cache = new DecodedArtworkCache<int, string>(128, _ => throw new InvalidOperationException());
        Assert.False(cache.Park(1, "oversize", 129));
        Assert.False(cache.Park(2, "unknown", 0));
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void PrefetchFillsOnlySpareCapacityAndPressureDropsItBeforeShownArt()
    {
        var evicted = new List<string>();
        var cache = new DecodedArtworkCache<int, string>(8, evicted.Add);
        Assert.True(cache.Park(1, "shown", 4));
        Assert.True(cache.Park(2, "prefetched", 4, onlySpare: true));
        Assert.False(cache.Park(3, "waiting", 4, onlySpare: true));
        Assert.Empty(evicted);
        cache.Resize(4);
        Assert.Equal(["prefetched"], evicted);
        Assert.True(cache.TryTake(1, out _));
        cache.Resize(0);
        Assert.Equal(["prefetched"], evicted);
    }
}
