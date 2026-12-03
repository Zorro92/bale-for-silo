using Bale.Xbox.Views;

namespace Bale.Core.Tests;

/// <summary>Home's Back: focus Windows puts on another row's card while the remembered row is still being built.</summary>
public class ReturnFocusGuardTests
{
    [Fact]
    public void StrayFocusDuringARestoreIsNotTheViewersUntilTheRestoreEnds()
    {
        var target = new object();
        var nextRowFirstCard = new object();
        var guard = new ReturnFocusGuard();
        Assert.True(guard.Accepts(nextRowFirstCard));

        var token = guard.Begin(target);
        // Row 1 has no containers yet: Windows focuses row 2's first card. It must not count.
        Assert.False(guard.Accepts(nextRowFirstCard));
        Assert.True(guard.Accepts(target));

        guard.End(token);
        Assert.Null(guard.Target);
        Assert.True(guard.Accepts(nextRowFirstCard));
    }

    [Fact]
    public void AnOlderRestoreEndingDoesNotEndANewerOne()
    {
        var guard = new ReturnFocusGuard();
        var first = guard.Begin(new object());
        var newer = new object();
        var second = guard.Begin(newer);
        guard.End(first);
        Assert.Same(newer, guard.Target);
        guard.End(second);
        Assert.Null(guard.Target);
    }
}
