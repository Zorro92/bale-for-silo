using Bale.Core.Detail;

namespace Bale.Core.Tests;

public sealed class SeasonTabDwellTests
{
    [Fact]
    public void PM_Series_2_And_TM_10_FastPassSelectsNothing_At70MsSelectsTheRestingTabOnce()
    {
        var dwell = new SeasonTabDwell();
        dwell.Begin(1, 100);
        Assert.Null(dwell.Take(1, 169));
        dwell.Begin(2, 169);
        Assert.Null(dwell.Take(1, 170));
        Assert.Null(dwell.Take(2, 238));
        Assert.Equal(2, dwell.Take(2, 239));
        Assert.Null(dwell.Take(2, 240));

        dwell.Begin(3, 280);
        dwell.Cancel();
        Assert.Null(dwell.Take(3, 400));
    }
}
