using Bale.Xbox.Controls;
using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    private readonly SkylineModalDialog? _landingSynopsisReader;
    private CompactHeroLayer? _landingSynopsisHero;

    private Button? LandingSynopsisButton => _landingSynopsisHero?.EditorialBlock.OverviewButton is { IsTabStop: true } button
        ? button : null;

    private void AttachLandingSynopsis(CompactHeroLayer? hero)
    {
        if (!LayoutV2.Enabled) return;
        if (!ReferenceEquals(_landingSynopsisHero, hero))
        {
            if (_landingSynopsisHero is { } old)
            {
                var previous = old.EditorialBlock.OverviewButton;
                previous.Click -= OnLandingSynopsisClick;
                previous.PreviewKeyDown -= OnLandingSynopsisKeyDown;
                previous.IsTabStop = previous.IsHitTestVisible = false;
                old.IsHitTestVisible = old.EditorialBlock.IsHitTestVisible = false;
            }
            _landingSynopsisHero = hero;
            if (hero is not null)
            {
                var button = hero.EditorialBlock.OverviewButton;
                button.Click += OnLandingSynopsisClick;
                button.PreviewKeyDown += OnLandingSynopsisKeyDown;
            }
        }
        if (hero is null) return;
        var readable = !string.IsNullOrWhiteSpace(hero.EditorialBlock.Overview.Text);
        hero.IsHitTestVisible = hero.EditorialBlock.IsHitTestVisible = readable;
        hero.EditorialBlock.OverviewButton.IsTabStop = hero.EditorialBlock.OverviewButton.IsHitTestVisible = readable;
    }

    internal void DetachLandingSynopsisForHandoff() => AttachLandingSynopsis(null);

    private void OnLandingSynopsisClick(object sender, RoutedEventArgs args)
    {
        if (_landingSynopsisReader is not { IsOpen: false } reader || _shownMarquee?.Card is not { } card) return;
        reader.ShowReader(card.EpisodeTitle ?? card.Title, card.Overview ?? string.Empty);
    }

    private void OnLandingSynopsisKeyDown(object sender, KeyRoutedEventArgs args)
    {
        switch (SettingsInput.VerticalStep(args.Key))
        {
            case -1: ShellPage.Current?.FocusSelectedTab(); break;
            case 1: FocusRow(0); break;
            default:
                if (SettingsInput.HorizontalStep(args.Key) == 0) return;
                break;
        }
        args.Handled = true;
    }

    public bool OnBack() => _landingSynopsisReader?.Dismiss() == true;
}
