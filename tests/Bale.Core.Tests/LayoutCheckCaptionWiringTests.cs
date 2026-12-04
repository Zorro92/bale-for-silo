namespace Bale.Core.Tests;

/// <summary>
/// bale-debug.sh layout-check on a focused card whose caption marquee is running: the check measures the caption's clip box,
/// not the copies moving through it (which reported "left edge -24" while the text scrolled).
/// </summary>
public sealed class LayoutCheckCaptionWiringTests
{
    [Fact]
    public void TheScrollingCaptionIsMeasuredByItsClipBox()
    {
        var scroll = Source("Services/CardCaptionScroll.cs");
        Assert.Contains("internal const string ClipName = \"CaptionScrollClip\";", scroll);
        Assert.Contains("var clip = new Canvas { Name = ClipName,", scroll);
        var check = Source("Services/DebugServer.LayoutCheck.cs");
        var clip = check.IndexOf("node.Name == CardCaptionScroll.ClipName", StringComparison.Ordinal);
        var text = check.IndexOf("TextBox(text)));", StringComparison.Ordinal);
        Assert.True(clip >= 0 && clip < text);
        Assert.Contains("if (captionClips.Add(clip))", check);
        Assert.Contains("Box(Bounds(clip, null))", check);
    }

    private static string Source(string path) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xbox-src", path)).ReplaceLineEndings("\n");
}
