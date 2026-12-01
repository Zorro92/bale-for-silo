#if DEBUG_SERVER
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Services;

internal static class DebugReentryVisuals
{
    /// <summary>
    /// A shell-wide re-entry ablation is off for <paramref name="host"/>: only hosts inside the returning cached shell,
    /// never the outgoing Detail/Settings page or a page of the root frame.
    /// </summary>
    internal static bool Disabled(DependencyObject host, string name)
    {
        if (DebugReentry.Switches.Enabled(name)) return false;
        for (DependencyObject? node = host; node is not null; node = VisualTreeHelper.GetParent(node))
            if (node is ShellPage shell) return shell.DebugIsReentry;
        return false;
    }
}
#endif
