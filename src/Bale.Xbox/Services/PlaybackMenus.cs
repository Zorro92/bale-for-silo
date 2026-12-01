namespace Bale.Xbox.Services;

internal static class PlaybackMenus
{
    private static readonly PlaybackMenuState State = new(ex => Log.Info($"Playback menu teardown hr=0x{unchecked((uint)ex.HResult):X8}"));

    internal static void Register(IPlaybackMenuTree menu) => State.Register(menu);
    internal static void NavigationChanged(bool player) => State.NavigationChanged(player);
    internal static void Restore(Action rebuild) => State.Restore(rebuild);

    internal static void TakeOver()
    {
#if DEBUG_SERVER
        var teardown = DebugReentry.Switches.Enabled("playback-teardown");
#else
        const bool teardown = true;
#endif
        State.TakeOver(teardown);
    }
}
