using Bale.Xbox.Controls;
using Bale.Xbox.Services;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    private CompactHeroLayer? _landingSynopsisHero;

    /// <summary>
    /// A landing's info box is not focusable (ui-spec B.1, §6.3): its synopsis stays out of the focus order, and only
    /// Detail's synopsis opens the reader. The hero layer is shared with Detail, which sets its own focus state on the
    /// same button, so a landing clears that state whenever it takes the hero.
    /// </summary>
    private void AttachLandingSynopsis(CompactHeroLayer? hero)
    {
        if (!LayoutV2.Enabled) return;
        if (_landingSynopsisHero is { } old) MakeUnfocusable(old);
        _landingSynopsisHero = hero;
        if (hero is not null) MakeUnfocusable(hero);
    }

    internal void DetachLandingSynopsisForHandoff() => AttachLandingSynopsis(null);

    private static void MakeUnfocusable(CompactHeroLayer hero)
    {
        var button = hero.EditorialBlock.OverviewButton;
        button.IsTabStop = button.IsHitTestVisible = false;
        hero.IsHitTestVisible = hero.EditorialBlock.IsHitTestVisible = false;
    }
}
