using Bale.Xbox.Services;

namespace Bale.Core.Tests;

/// <summary>The navlog "DetailOpen timing" line: when it is printed and what each figure measures.</summary>
public class DebugDetailOpenTimingTests
{
    [Fact]
    public void PrintsOnceEveryFigureThatAppliesIsIn()
    {
        var now = 0L;
        var timing = new DebugDetailOpenTiming(() => now, frequency: 1000);
        string? printed = null;
        timing.Completed = line => printed = line;
        timing.Begin();
        now = 2;
        timing.MarkDataStart(preloaded: true);
        now = 3;
        timing.MarkDataReady();
        now = 40;
        timing.ArtRequested(logo: true);
        timing.ArtRequested(logo: false);
        Assert.Null(timing.MarkHero());
        now = 90;
        Assert.Null(timing.RecordLayoutPass());
        now = 120;
        Assert.Null(timing.MarkCastRail(none: false));
        now = 300;
        Assert.Null(timing.MarkArt(logo: true));
        now = 500;
        Assert.Null(timing.MarkTransition());
        now = 650;
        var line = timing.MarkArt(logo: false);
        Assert.Equal("total=650ms data=1ms(preloaded=yes) hero=40ms firstLayout=90ms art=650ms(logo=300ms,backdrop=650ms) "
            + "castRail=120ms transition=500ms", line);
        Assert.Equal(line, printed);
        Assert.False(timing.IsActive);
        Assert.Null(timing.MarkTransition());
    }

    [Fact]
    public void ArtNotLoadedAndNoCastRowDoNotHoldTheLine()
    {
        var now = 0L;
        var timing = new DebugDetailOpenTiming(() => now, frequency: 1000);
        timing.Begin();
        // A logo opened for a landing preview, not requested by this opening, is not counted.
        Assert.Null(timing.MarkArt(logo: true));
        now = 10;
        timing.MarkHero();
        now = 20;
        timing.RecordLayoutPass();
        now = 30;
        timing.MarkCastRail(none: true);
        now = 400;
        Assert.Equal("total=400ms data=-(preloaded=-) hero=10ms firstLayout=20ms art=-(logo=-,backdrop=-) castRail=none transition=400ms",
            timing.MarkTransition());
    }

    [Fact]
    public void LayoutBeforeTheHeroIsNotTheFirstLayoutAndLeavingEarlyPrintsIncomplete()
    {
        var now = 0L;
        var timing = new DebugDetailOpenTiming(() => now, frequency: 1000);
        Assert.Null(timing.Abandon());
        timing.Begin();
        now = 5;
        Assert.Null(timing.RecordLayoutPass());
        now = 8;
        timing.MarkDataStart(preloaded: false);
        now = 700;
        timing.MarkDataReady();
        timing.MarkHero();
        now = 750;
        timing.RecordLayoutPass();
        Assert.Equal("total=750ms data=692ms(preloaded=no) hero=700ms firstLayout=750ms art=-(logo=-,backdrop=-) castRail=- transition=- incomplete",
            timing.Abandon());
        Assert.False(timing.IsActive);
    }

    [Fact]
    public void StepsFollowTheFiguresInTheOrderReached()
    {
        var now = 0L;
        var timing = new DebugDetailOpenTiming(() => now, frequency: 1000);
        timing.Begin();
        var ctor = timing.Now();
        now = 60;
        timing.Span("ctor", ctor);
        timing.At("navigatedTo");
        now = 70;
        timing.At("navigatedTo");
        timing.MarkHero();
        timing.RecordLayoutPass();
        timing.MarkCastRail(none: true);
        now = 300;
        timing.At("fadeStart");
        var fade = timing.Now();
        now = 540;
        timing.Span("fade", fade);
        Assert.Equal("total=540ms data=-(preloaded=-) hero=70ms firstLayout=70ms art=-(logo=-,backdrop=-) castRail=none transition=540ms"
            + " | ctor=60ms navigatedTo@60ms fadeStart@300ms fade=240ms", timing.MarkTransition());
    }
}
