#if DEBUG_SERVER
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Bale.Xbox;

public sealed partial class ShellPage
{
    private const string CascadeClose = "close-cascade";
    private const string CascadeContent = "cascade-to-content";
    private const string CascadeSections = "library-to-sections";
    private const string CascadeLibraries = "sections-to-library";

    // The shell owns the Home entry across tab switches, even when its inner frame replaces BrowsePage.
    internal FocusMemory HomeFocusMemory { get; private set; } = new();

    internal void NoteLandingFocusInput()
    {
        if (ContentFrame.Content is BrowsePage browse) browse.NoteHomeFocusInput();
    }

    internal void LandingFocusSwitchChanged()
    {
        if (ContentFrame.Content is BrowsePage browse) browse.HomeFocusSwitchChanged();
    }

    internal bool RoutesLandingFocus => ContentFrame.Content is BrowsePage;

    internal FocusRoute? RouteLandingFocus(DependencyObject? source, XamlFocusRouter.Input input)
    {
        if (ContentFrame.Content is not BrowsePage browse) return null;
        // The reader owns directional input so its synopsis scrolls while Close holds focus.
        if (LandingSynopsisReader.IsOpen && input.Key != FocusInput.Back) return null;
        var tabs = _tabs.Select(ButtonFor).OfType<Control>();
        var topBar = XamlFocusRouter.Controls(FocusMap.TopBar, [SearchButton, .. tabs, AvatarButton],
            selected: ButtonFor(_selected));
        var menuAnchor = FocusManager.GetFocusedElement() as Control;
        var canEnterMenu = ReferenceEquals(menuAnchor, AvatarButton) ||
            menuAnchor?.DataContext is TabView { LibraryTab.Libraries.Count: > 0 } or TabView { Page: "foryou" };

        var overlay = browse.RouterCardOverlay;
        var captures = true;
        if (overlay is null) (overlay, captures) = RouterShellOverlay(source);

        var rows = browse.RouterRows(source).ToArray();
        IReadOnlyList<XamlFocusRouter.Binding> bindings = [topBar, .. rows];
        var map = FocusMap.Landing(topBar.Zone, rows.Select(binding => binding.Zone), browse.RouterIsHome) with
        {
            RememberedContent = browse.RouterRememberedContent,
            MenuAnchorItem = canEnterMenu ? topBar.Locate(source) : null,
            Overlay = overlay is null ? null : new FocusOverlay(overlay.Zone, captures),
        };
        var result = XamlFocusRouter.Apply(map, bindings, source, input, overlay,
            closeOverlay: () => { if (!CardMenuHost.CloseActive()) OnBack(); },
            enterMenu: () => OpenTopBarMenu(menuAnchor),
            onDirection: browse.RouterCancelPendingFocus,
            namedEdge: RouteCascadeEdge);
        if (result?.Kind == FocusRouteKind.Home && _tabs.Count > 0)
        {
            Select(_tabs[0]);
            ButtonFor(_tabs[0])?.Focus(FocusState.Programmatic);
        }
        return result;
    }

    private (XamlFocusRouter.Binding? Binding, bool Captures) RouterShellOverlay(DependencyObject? source)
    {
        if (SignOutPrompt.IsOpen) return (SignOutPrompt.RouterZone(), true);
        if (ProfilePanel.Visibility == Visibility.Visible)
        {
            var profile = XamlFocusRouter.Controls("profile-menu",
                [HistoryRow, RequestsRow, SettingsRow, SwitchProfileRow, AddProfileRow, ChangeAccountRow, SignOutRow],
                layout: FocusZoneLayout.Vertical);
            return (profile, _profileMenuEntered || IsWithin(source, ProfilePanel));
        }

        if (_forYouMenu.IsOpen)
        {
            var forYou = XamlFocusRouter.Controls("for-you-menu", ForYouPanel.Rows, layout: FocusZoneLayout.Vertical);
            return (WithCascadeEdges(forYou), IsWithin(source, ForYouPanel));
        }
        if (!_libraryMenu.IsOpen) return (null, false);

        var inFlyout = IsWithin(source, LibrarySectionPanel);
        var single = SingleLibrarySections.Visibility == Visibility.Visible;
        var list = inFlyout ? LibrarySectionRows : single ? SingleLibrarySections : LibraryRows;
        var library = XamlFocusRouter.Controls("library-menu", CascadeButtons(list),
            layout: FocusZoneLayout.Vertical, focus: row =>
            {
                if (row.Focus(FocusState.Keyboard)) row.StartBringIntoView();
            });
        return (WithCascadeEdges(library, left: inFlyout ? CascadeLibraries : null,
            right: !single && !inFlyout ? CascadeSections : null),
            inFlyout || IsWithin(source, LibraryPanel));
    }

    private static XamlFocusRouter.Binding WithCascadeEdges(XamlFocusRouter.Binding binding, string? left = null, string? right = null) =>
        binding with
        {
            Zone = binding.Zone with
            {
                Up = FocusEdge.Named(CascadeClose),
                Down = FocusEdge.Named(CascadeContent),
                Left = left is null ? default : FocusEdge.Named(left),
                Right = right is null ? default : FocusEdge.Named(right),
            },
        };

    private void RouteCascadeEdge(string edge)
    {
        switch (edge)
        {
            case CascadeClose: DismissCascade(); break;
            case CascadeContent: DismissCascade(toContent: true); break;
            case CascadeSections when FocusManager.GetFocusedElement() is Control row: EnterLibraryFlyout(row); break;
            case CascadeLibraries: _cascadeAnchor?.Focus(FocusState.Keyboard); break;
        }
    }
}
#endif
