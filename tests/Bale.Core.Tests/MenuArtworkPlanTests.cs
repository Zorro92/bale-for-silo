using Bale.Core.Browse;

namespace Bale.Core.Tests;

public sealed class MenuArtworkPlanTests
{
    [Fact]
    public void BudgetUsesTheAppLimitAndKeepsHeadroomAtEveryPressureLevel()
    {
        const long limit = 3328L * 1024 * 1024;
        Assert.Equal(limit / 20, MenuArtworkBudget.Capacity(limit, MenuArtworkPressure.Normal));
        Assert.Equal(limit / 40, MenuArtworkBudget.Capacity(limit, MenuArtworkPressure.High));
        Assert.Equal(0, MenuArtworkBudget.Capacity(limit, MenuArtworkPressure.OverLimit));
        Assert.Equal(0, MenuArtworkBudget.Capacity(MenuArtworkBudget.Reserve, MenuArtworkPressure.Normal));
        Assert.Equal(1, MenuArtworkBudget.Headroom(limit, limit - MenuArtworkBudget.Reserve - 1));
        Assert.Equal(0, MenuArtworkBudget.Headroom(limit, limit - MenuArtworkBudget.Reserve + 1));
    }

    [Fact]
    public void FocusAndItsVisibleRowWinBeforeOtherRowsEdgesAndSettledPrefetch()
    {
        var plan = MenuArtworkPlan.For([
            new(6, 2, default, default),
            new(8, 2, new(1, 3), new(0, 4)),
            new(5, 2, new(1, 3), new(0, 4)),
        ], new(1, 2));
        Assert.Equal([new(1, 2), new(1, 1), new(2, 1), new(2, 2),
            new(1, 0), new(1, 3), new(2, 0), new(2, 3)], plan.Visible);
        Assert.Equal([new(1, 4), new(1, 5), new(0, 0), new(0, 1)], plan.Prefetch);
        Assert.Equal(TimeSpan.FromMilliseconds(150), MenuArtworkPlan.Settle);
    }

    [Fact]
    public void PrefetchFillsTheNextRowsFirstViewportEvenBeforeItsRailExists()
    {
        var plan = MenuArtworkPlan.For([
            new(10, 2, default, default),
            new(20, 3, new(4, 7), new(3, 8)),
            new(20, 4, default, default),
            new(20, 8, default, default),
        ], new(1, 6));

        Assert.Equal([new(2, 0), new(2, 1), new(2, 2), new(2, 3),
            new(1, 8), new(1, 9), new(0, 0), new(0, 1)], plan.Prefetch);
    }
}
