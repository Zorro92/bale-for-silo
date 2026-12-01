namespace Bale.Core.Detail;

/// <summary>
/// Side-anchored placement for the Detail action popover, matching tvOS
/// TVActionPopoverHostModifier.placement (TVActionPopoverMenu.swift:400-443)
/// halved from 1920x1080 points to Bale's 960x540 effective-pixel canvas.
/// </summary>
public static class ActionPopoverPlacement
{
    /// <summary>TVActionPopoverMenu.swift:54 (560 pt = 280 epx).</summary>
    public const double PanelWidth = 280;

    /// <summary>TVActionPopoverMenu.swift:400 (16 pt = 8 epx).</summary>
    public const double AnchorGap = 8;

    /// <summary>TVActionPopoverMenu.swift:401 (48 pt = 24 epx).</summary>
    public const double ScreenInset = 24;

    public readonly record struct Result(double X, double Y, double MaxHeight, bool OpensLeft);

    /// <summary>
    /// Places the panel beside the trigger on its trailing side when there is room,
    /// falling back to the leading side near the right edge, and top-aligning with
    /// the trigger while clamping inside the screen inset.
    /// </summary>
    public static Result Compute(
        double anchorLeft,
        double anchorTop,
        double anchorRight,
        double panelWidth,
        double panelHeight,
        double canvasWidth,
        double canvasHeight,
        double anchorGap = AnchorGap,
        double screenInset = ScreenInset)
    {
        var rightX = anchorRight + anchorGap;
        var fitsRight = rightX + panelWidth <= canvasWidth - screenInset;
        double x;
        bool opensLeft;
        if (fitsRight)
        {
            x = rightX;
            opensLeft = false;
        }
        else
        {
            var leftX = anchorLeft - anchorGap - panelWidth;
            if (leftX >= screenInset)
            {
                x = leftX;
                opensLeft = true;
            }
            else
            {
                x = Math.Max(screenInset, canvasWidth - screenInset - panelWidth);
                opensLeft = false;
            }
        }

        var maxHeight = Math.Max(0, canvasHeight - screenInset * 2);
        var effectiveHeight = panelHeight > 0 ? Math.Min(panelHeight, maxHeight) : 0;
        var maxY = canvasHeight - screenInset - effectiveHeight;
        var y = Math.Max(screenInset, Math.Min(anchorTop, maxY));
        return new Result(x, y, maxHeight, opensLeft);
    }
}
