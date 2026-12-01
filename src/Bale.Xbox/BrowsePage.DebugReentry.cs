#if DEBUG_SERVER
using Bale.Xbox.Services;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    private bool _debugEverLoaded;
    private bool _debugReentry;

    /// <summary>Set only around the return's FocusContent while the "focus" ablation is off: no card is restored.</summary>
    private bool _debugSkipCardFocus;

    /// <summary>
    /// The same Browse page loads again only when the cached shell comes back (Back from Detail, Settings, the
    /// player…): a tab switch navigates to a new page. Re-entry stays set for the rest of this page's life.
    /// </summary>
    private void DebugNoteLoaded()
    {
        _debugReentry = _debugEverLoaded;
        _debugEverLoaded = true;
    }

    /// <summary>
    /// The re-entry ablation <paramref name="name"/> is off and this is a returning Home (docs/ui-memory.md, "Home
    /// re-entry bisect"). Library and For You Browse pages are never ablated.
    /// </summary>
    private bool DebugReentryOff(string name) => _debugReentry && IsHome && !DebugReentry.Switches.Enabled(name);
}
#endif
