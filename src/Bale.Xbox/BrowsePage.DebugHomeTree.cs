#if DEBUG_SERVER
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;

namespace Bale.Xbox;

/// <summary>
/// Home's side of the re-entry experiments "shell-cache" and "home-tree" (docs/ui-memory.md, "Fresh shell and Home tree").
/// Both build Home's rails again from rows already read, never from a new read, and put the remembered card, each row's
/// remembered card and the rails' offsets back; the return refresh then runs as on a cached return.
/// <list type="bullet">
/// <item>"shell-cache=off": the shell holding this page is dropped from the Frame's cache. <see cref="DebugHomeHandoff"/>
/// gives the next shell's Home what it needs (<see cref="DebugSeedHome"/>), and <see cref="DebugRetireRails"/> releases
/// this page's rails once the dropped shell has unloaded.</item>
/// <item>"home-tree=off": the cached shell stays, but when it leaves the tree Home drops its rails, cards and their
/// decoded art (<see cref="DebugDetachHomeTree"/>) and builds them again on its next Loaded
/// (<see cref="ReattachTree"/>).</item>
/// </list>
/// </summary>
public sealed partial class BrowsePage
{
    /// <summary>"shell-cache": what the next shell's Home needs from this one, or null when it has no rows to give.</summary>
    internal DebugHomeHandoff? DebugHomeHandoff() =>
        IsHome && _homeClient is { } client && _homeState.AvailableRows.Count > 0
            ? new DebugHomeHandoff(client, _homeProfile, _homeState.AvailableRows, CaptureTreeView())
            : null;

    /// <summary>
    /// "shell-cache": a fresh shell's Home (OnNavigatedTo) starts from the dropped Home's rows and view instead of its first
    /// read. False when there is nothing for it, and the ordinary first load runs.
    /// </summary>
    private bool DebugSeedHome()
    {
        if (!IsHome || Session.Client is not { } client
            || DebugShellHandoffs.TakeHome(client, client.ProfileId) is not { } home) return false;
        try
        {
            DebugSeed(client, home);
            return true;
        }
        catch (Exception ex)
        {
            // The ordinary first load fills Home instead.
            Log.Error("Home seed", ex);
            return false;
        }
    }

    private void DebugSeed(Bale.Core.SiloClient client, DebugHomeHandoff home)
    {
        _homeClient = client;
        _homeProfile = client.ProfileId;
        _homeState.SetLayout(HomeSectionSettings.Load(client));
        _homeState.SetRows(home.AvailableRows);
        // The state the dropped page was left in: shown, then hidden by the navigation with return focus pending. Loaded's
        // ShowHome then holds the return read behind focus restoration, as it does on the cached page.
        _homeState.OnShown();
        _homeState.OnHidden();
        _homeReturnPending = true;
        if (RebuildTreeRows(_homeState.Rows, home.View))
            ShowMarquee((_lastCard?.Card as CardView) ?? _rows[0].Cards.OfType<CardView>().First(), refresh: true);
        else
            ShowEmpty(focus: false);
        DebugUiMemory.State.Count(DebugUiCounter.HomeSeeded);
        Log.Info($"Home: seeded {_rows.Count} rows from the dropped shell (no read)");
    }

    /// <summary>The optional menu-navigation experiment shares production's playback tree machinery.</summary>
    private void DebugDetachHomeTree()
    {
        if (!IsHome || IsLoaded || DebugReentry.Switches.Enabled("home-tree")) return;
        DetachTree(playback: false);
    }

    /// <summary>"shell-cache": this page's shell was dropped and has unloaded; release its rails for good.</summary>
    internal int DebugRetireRails()
    {
        _detachedTree = null;
        _pendingTreeOffsets = null;
        MarqueeLogo.Source = null;
        return _rows.Count == 0 ? 0 : ReleaseTreeRows();
    }
}
#endif
