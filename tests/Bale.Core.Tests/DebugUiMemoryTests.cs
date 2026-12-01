using System.Runtime.CompilerServices;
using Bale.Xbox.Services;

namespace Bale.Core.Tests;

public class DebugUiMemoryTests
{
    [Fact]
    public void RepeatedNavigationOfACachedPageCountsItsIdentityOnce()
    {
        var state = new DebugUiMemoryState();
        var home = new object();
        var detail = new object();
        state.Track(home, DebugUiObjectKind.Page);
        state.Track(home, DebugUiObjectKind.Page);
        state.Track(detail, DebugUiObjectKind.DetailPage);
        state.Track(detail, DebugUiObjectKind.DetailPage);
        Assert.Contains("live pages=2 Detail=1 Detail models=0 Detail created=1", state.Describe());
        GC.KeepAlive(home);
        GC.KeepAlive(detail);
    }

    [Fact]
    public void LifetimeDiagnosticsDoNotKeepPagesModelsOrArtRecipesAliveAfterGc()
    {
        var state = new DebugUiMemoryState();
        var targets = RegisterDepartedDetail(state);
        for (var i = 0; i < 2; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
        Assert.All(targets, target => Assert.False(target.TryGetTarget(out _)));
        Assert.Equal("live pages=0 Detail=0 Detail models=0 Detail created=1; registered recipes images=0 surfaces=0 shadows=0 samples=0", state.Describe());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference<object>[] RegisterDepartedDetail(DebugUiMemoryState state)
    {
        var page = new object();
        var model = new object();
        var art = new object();
        state.Track(page, DebugUiObjectKind.DetailPage);
        state.Track(model, DebugUiObjectKind.DetailModel);
        state.Track(art, DebugUiObjectKind.Resource, new(Images: 24, Surfaces: 1, Shadows: 2));
        Assert.Contains("Detail=1 Detail models=1 Detail created=1", state.Describe());
        Assert.Contains("registered recipes images=24 surfaces=1 shadows=2 samples=0", state.Describe());
        return [new(page), new(model), new(art)];
    }
}
