#if DEBUG_SERVER
using Windows.UI.Xaml.Navigation;

namespace Bale.Xbox;

public sealed partial class ShellPage
{
    /// <summary>
    /// The cached shell came back on Back (Detail, Settings, the player…) and keeps its tabs and content: the case the
    /// re-entry ablations act on (docs/ui-memory.md, "Home re-entry bisect"). False after any other navigation.
    /// </summary>
    internal bool DebugIsReentry { get; private set; }

    /// <summary>
    /// Called by PageFrame's Navigated handler and by OnNavigatedTo, whichever the Frame runs first; both compute the
    /// same answer from the same inputs (the condition OnNavigatedTo's cached-return branch tests).
    /// </summary>
    internal bool DebugNoteNavigation(NavigationMode mode) => DebugIsReentry = mode == NavigationMode.Back && _tabs.Count > 0;
}
#endif
