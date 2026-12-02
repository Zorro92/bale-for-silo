namespace Bale.Core.Detail;

public enum DetailTopBarUpAction
{
    StayInDetail,
    EnterTopBar,
}

public enum DetailTopBarDownAction
{
    OpenProfileMenu,
    OpenCascadeMenu,
    ReturnToDetailHero,
    FocusShellContent,
}

public enum DetailTopBarBackAction
{
    DismissSignOut,
    DismissProfileMenu,
    DismissCascade,
    ReturnToDetailHero,
    PassToDetailPage,
}

public enum DetailTopBarRouteKind
{
    Shell,
    Detail,
    Other,
}

/// <summary>
/// Opacity, focus routing, Back priority, backstack cleanup and non-overlapping hero layout constants
/// for the dimmed top bar on Detail pages (debug preview switch detail-topbar=off|dim).
/// </summary>
public static class DetailTopBarPolicy
{
    /// <summary>Landing-page resting top bar opacity while focus is in page content (ShellPage.xaml.cs).</summary>
    public const double LandingDimOpacity = 0.7;

    /// <summary>Detail-page resting top bar opacity while focus is in Detail content (45–55% target).</summary>
    public const double DetailDimOpacity = 0.5;

    /// <summary>Full opacity when focus is inside the top bar or its dropdowns.</summary>
    public const double FocusedOpacity = 1.0;

    /// <summary>Top bar bottom edge in 960×540 epx (SkylineBarTop 28 + SkylineBarHeight 32).</summary>
    public const double TopBarBottom = 60.0;

    /// <summary>Movie and Request Detail hero top inset under detail-topbar=dim (8 epx clearance below 60 epx bar).</summary>
    public const double MovieHeroTopInset = 68.0;

    /// <summary>Series Detail hero top inset under detail-topbar=dim (4 epx clearance below 60 epx bar).</summary>
    public const double SeriesHeroTopInset = 64.0;

    /// <summary>
    /// Series Detail TitleSlot / TitleLogo max height under detail-topbar=dim: fits 1-line title + 1-line episode
    /// subtitle (39.6 + 2 + 18.9 = 60.5 epx) and logos up to 61 epx while keeping the pinned episode rail above 513 epx.
    /// </summary>
    public const double SeriesTitleSlotHeight = 61.0;

    /// <summary>
    /// Series Detail Synopsis height under detail-topbar=dim: 3 lines at LineHeight 15.1 = 45.3 epx, reclaiming 8 epx
    /// from the default 56 epx box so +27 (hero top 37->64) - 19 (title 80->61) - 8 (synopsis 56->48) = 0 epx net shift.
    /// </summary>
    public const double SeriesSynopsisHeight = 48.0;

    public static double Opacity(bool isDetailPage, bool focusInTopBar) =>
        focusInTopBar ? FocusedOpacity : isDetailPage ? DetailDimOpacity : LandingDimOpacity;

    public static DetailTopBarUpAction OnUpFromTopDetailRow(bool topBarVisible, bool modalOpen) =>
        topBarVisible && !modalOpen ? DetailTopBarUpAction.EnterTopBar : DetailTopBarUpAction.StayInDetail;

    public static DetailTopBarDownAction OnDownFromTopBar(bool isAvatar, bool hasCascadeMenu, bool onDetailPage)
    {
        if (isAvatar) return DetailTopBarDownAction.OpenProfileMenu;
        if (hasCascadeMenu) return DetailTopBarDownAction.OpenCascadeMenu;
        return onDetailPage ? DetailTopBarDownAction.ReturnToDetailHero : DetailTopBarDownAction.FocusShellContent;
    }

    public static DetailTopBarBackAction OnBackOnDetail(bool signOutOpen, bool profileMenuOpen, bool cascadeOpen, bool focusInTopBar)
    {
        if (signOutOpen) return DetailTopBarBackAction.DismissSignOut;
        if (profileMenuOpen) return DetailTopBarBackAction.DismissProfileMenu;
        if (cascadeOpen) return DetailTopBarBackAction.DismissCascade;
        return focusInTopBar ? DetailTopBarBackAction.ReturnToDetailHero : DetailTopBarBackAction.PassToDetailPage;
    }

    /// <summary>
    /// Counts trailing Detail entries that sit directly above the newest Shell entry in the root BackStack,
    /// so leaving Detail via a top-bar tab or menu pops straight back to Shell without stale Detail entries.
    /// </summary>
    public static int BackStackTrimCount(IReadOnlyList<DetailTopBarRouteKind> backStack)
    {
        var detailCount = 0;
        for (var i = backStack.Count - 1; i >= 0; i--)
        {
            if (backStack[i] == DetailTopBarRouteKind.Detail)
            {
                detailCount++;
                continue;
            }
            return backStack[i] == DetailTopBarRouteKind.Shell ? detailCount : 0;
        }
        return 0;
    }
}
