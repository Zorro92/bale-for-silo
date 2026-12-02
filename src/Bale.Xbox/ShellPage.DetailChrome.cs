#if DEBUG_SERVER
using Bale.Core.Detail;
using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Bale.Xbox;

/// <summary>
/// Hosts ShellPage's existing top bar and dropdown overlays in the root PageFrame's ChromeOverlay when
/// debug layout preview detail-topbar=dim is active. DetailPage and RequestDetailPage stay on the root
/// PageFrame (preserving Home rebuild-on-return and playback teardown), while the top bar remains live
/// above them at 50% opacity and rises to 100% on focus. PlayerPage and non-detail pushed pages hide it.
/// </summary>
public sealed partial class ShellPage
{
    private static ShellPage? _detailChromeOwner;
    private PageFrame? _chromeRoot;
    private Action? _pendingDetailExitAction;

    private bool IsDetailChromeAttached => _chromeRoot is not null && ReferenceEquals(_detailChromeOwner, this);
    private bool IsOnDetailPage => IsDetailChromeAttached && IsDetailRoute(_chromeRoot?.Content);
    private Frame? ActiveRootFrame => _chromeRoot ?? Frame;
    private bool IsActiveChromeOwner => ReferenceEquals(Current, this) || IsDetailChromeAttached;

    private static bool IsDetailRoute(object? content) => content is DetailPage or RequestDetailPage;

    private void AttachDetailChromeIfEnabled()
    {
        if (!DebugLayoutPreview.UseDimDetailTopBar) return;
        if (Frame is not PageFrame rootFrame) return;
        if (ReferenceEquals(_chromeRoot, rootFrame) && ReferenceEquals(_detailChromeOwner, this))
        {
            UpdateDetailChromeForPage(rootFrame.Content);
            return;
        }

        _detailChromeOwner?.DetachDetailChrome();
        Root.GotFocus -= OnAnyFocus;
        Root.GettingFocus -= OnRootGettingFocus;
        Root.Children.Remove(ChromeLayer);
        rootFrame.SetChromeOverlay(ChromeLayer);
        rootFrame.GotFocus += OnAnyFocus;
        rootFrame.GettingFocus += OnRootGettingFocus;
        rootFrame.PageChanged += OnRootPageChanged;
        _chromeRoot = rootFrame;
        _detailChromeOwner = this;
        UpdateDetailChromeForPage(rootFrame.Content);
    }

    private void DetachDetailChrome()
    {
        if (_chromeRoot is { } rootFrame)
        {
            rootFrame.GotFocus -= OnAnyFocus;
            rootFrame.GettingFocus -= OnRootGettingFocus;
            rootFrame.PageChanged -= OnRootPageChanged;
            if (ReferenceEquals(_detailChromeOwner, this))
            {
                rootFrame.SetChromeOverlay(null);
            }
            _chromeRoot = null;
            Root.GotFocus += OnAnyFocus;
            Root.GettingFocus += OnRootGettingFocus;
        }

        if (ReferenceEquals(_detailChromeOwner, this))
        {
            _detailChromeOwner = null;
        }

        _pendingDetailExitAction = null;
        if (!Root.Children.Contains(ChromeLayer))
        {
            ChromeLayer.Visibility = Visibility.Visible;
            Root.Children.Add(ChromeLayer);
        }
    }

    private void OnRootPageChanged(object? content)
    {
        if (!IsDetailChromeAttached) return;
        if (content is MainPage or ProfilesPage)
        {
            DetachDetailChrome();
            return;
        }

        UpdateDetailChromeForPage(content);
    }

    private void UpdateDetailChromeForPage(object? content)
    {
        var show = ReferenceEquals(content, this) || IsDetailRoute(content);
        ClosePanels();
        ChromeLayer.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show)
        {
            var inBar = IsInTopBar(FocusManager.GetFocusedElement() as DependencyObject);
            TopBar.Opacity = DetailTopBarPolicy.Opacity(IsDetailRoute(content), inBar);
        }
    }

    private double ComputeTopBarOpacity(bool inBar) =>
        DetailTopBarPolicy.Opacity(IsOnDetailPage, inBar);

    /// <summary>Up from the Detail hero's top focus row enters the top bar at the selected tab (or avatar from Requests).</summary>
    internal static bool TryFocusDetailTopBar(bool modalOpen)
    {
        if (_detailChromeOwner is not { IsDetailChromeAttached: true } shell) return false;
        var visible = shell.ChromeLayer.Visibility == Visibility.Visible && shell.IsOnDetailPage;
        if (DetailTopBarPolicy.OnUpFromTopDetailRow(visible, modalOpen) != DetailTopBarUpAction.EnterTopBar)
        {
            return false;
        }

        var target = shell.ContentFrame.Content is RequestsPage
            ? shell.AvatarButton
            : shell._searchSelected ? (Control?)shell.SearchButton : shell.ButtonFor(shell._selected);
        return target?.Focus(FocusState.Programmatic) == true;
    }

    /// <summary>Back while focus is in the Detail top bar or its menus dismisses the menu or returns focus to the hero.</summary>
    internal static bool TryHandleDetailChromeBack(object? currentPage)
    {
        if (_detailChromeOwner is not { IsDetailChromeAttached: true } shell || !IsDetailRoute(currentPage))
        {
            return false;
        }

        if (shell.ChromeLayer.Visibility != Visibility.Visible) return false;

        var action = DetailTopBarPolicy.OnBackOnDetail(
            signOutOpen: shell.SignOutPrompt.IsOpen,
            profileMenuOpen: shell.ProfilePanel.Visibility == Visibility.Visible,
            cascadeOpen: shell._libraryMenu.IsOpen || shell._forYouMenu.IsOpen,
            focusInTopBar: shell.IsInTopBar(FocusManager.GetFocusedElement() as DependencyObject));

        switch (action)
        {
            case DetailTopBarBackAction.DismissSignOut:
                return shell.SignOutPrompt.Dismiss();
            case DetailTopBarBackAction.DismissProfileMenu:
                shell.DismissProfileMenu();
                return true;
            case DetailTopBarBackAction.DismissCascade:
                shell.DismissCascade();
                return true;
            case DetailTopBarBackAction.ReturnToDetailHero:
                return shell.FocusDetailHero();
            default:
                return false;
        }
    }

    private bool FocusDetailHero()
    {
        switch (_chromeRoot?.Content)
        {
            case DetailPage detail:
                detail.FocusHeroFromTopBar();
                return true;
            case RequestDetailPage requestDetail:
                requestDetail.FocusHeroFromTopBar();
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Selecting a tab, Search, Library section, For You item or Requests from Detail's top bar leaves Detail
    /// and navigates the shell's ContentFrame as if invoked on a landing page.
    /// </summary>
    private bool LeaveDetailForShellContent(Action apply)
    {
        if (!IsOnDetailPage || _chromeRoot is not { } rootFrame) return false;
        _pendingDetailExitAction = apply;
        TrimDetailEntriesAboveShell(rootFrame);
        if (rootFrame.CanGoBack && rootFrame.BackStack[^1].SourcePageType == typeof(ShellPage))
        {
            rootFrame.GoBack();
            return true;
        }

        rootFrame.Navigate(typeof(ShellPage));
        rootFrame.BackStack.Clear();
        return true;
    }

    private bool RunPendingDetailExitAction()
    {
        if (_pendingDetailExitAction is not { } pending) return false;
        _pendingDetailExitAction = null;
        pending();
        return true;
    }

    private static void TrimDetailEntriesAboveShell(Frame frame)
    {
        var kinds = frame.BackStack.Select(entry =>
            entry.SourcePageType == typeof(ShellPage) ? DetailTopBarRouteKind.Shell
            : entry.SourcePageType == typeof(DetailPage) || entry.SourcePageType == typeof(RequestDetailPage)
                ? DetailTopBarRouteKind.Detail
                : DetailTopBarRouteKind.Other).ToList();
        var trim = DetailTopBarPolicy.BackStackTrimCount(kinds);
        for (var i = 0; i < trim && frame.BackStack.Count > 0; i++)
        {
            frame.BackStack.RemoveAt(frame.BackStack.Count - 1);
        }
    }
}
#endif
