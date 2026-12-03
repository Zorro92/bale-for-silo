namespace Bale.Core.Layout;

public static class CaptionScroll
{
    public const double Speed = 30;
    public const double Gap = 16;
    public const double Fade = 4;
    public static readonly TimeSpan StartDelay = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan EndRest = TimeSpan.FromSeconds(1);

    public readonly record struct Motion(double Overflow, double RepeatOffset, TimeSpan AtEnd, TimeSpan AfterRest, TimeSpan Duration);

    public static Motion? Measure(double titleWidth, double viewportWidth)
    {
        if (!double.IsFinite(titleWidth) || !double.IsFinite(viewportWidth) || viewportWidth <= 0 || titleWidth <= viewportWidth)
            return null;
        var overflow = titleWidth - viewportWidth;
        var repeat = titleWidth + Gap;
        var atEnd = TimeSpan.FromSeconds(overflow / Speed);
        return new(overflow, repeat, atEnd, atEnd + EndRest, TimeSpan.FromSeconds(repeat / Speed) + EndRest);
    }
}
