#if DEBUG_SERVER
using Bale.Xbox.Services;
using Windows.UI.Xaml;

namespace Bale.Xbox;

public sealed partial class DetailPage
{
    private bool _debugWatchingOpen;

    /// <summary>
    /// The DetailOpen breakdown's layout figures: the first layout pass after the hero, and the cast row's first card laid
    /// out (or no cast row). Watches layout passes only while a Detail opening is timed.
    /// </summary>
    private void DebugWatchDetailOpen()
    {
        if (_debugWatchingOpen || !DebugDetailOpenTiming.Shared.IsActive) return;
        _debugWatchingOpen = true;
        LayoutUpdated += OnDebugOpenLayout;
    }

    private void OnDebugOpenLayout(object? sender, object e)
    {
        var timing = DebugDetailOpenTiming.Shared;
        if (timing.IsActive && _active)
        {
            timing.RecordLayoutPass();
            if (CastSection.Visibility != Visibility.Visible) timing.MarkCastRail(none: true);
            else if (_castRail.ContainerFor(_castRail.CardAt(0)) is FrameworkElement { ActualWidth: > 0 }) timing.MarkCastRail(none: false);
        }
        if (timing.IsActive && _active) return;
        LayoutUpdated -= OnDebugOpenLayout;
        _debugWatchingOpen = false;
    }
}
#endif
