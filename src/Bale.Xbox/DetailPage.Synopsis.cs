using Bale.Core.Detail;
using Bale.Xbox.Controls;
using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Bale.Xbox;

public sealed partial class DetailPage
{
    private TitleBlock? _synopsisEditorial;
    private CompactHeroLayer? _synopsisHero;
    private string _synopsisTitle = string.Empty;
    private string _synopsisText = string.Empty;

    private Button? FocusableSynopsis => _synopsisEditorial?.OverviewButton is
        { IsTabStop: true, Visibility: Visibility.Visible } button ? button : null;

    private void AttachSynopsis(TitleBlock? editorial, CompactHeroLayer? hero = null)
    {
        if (ReferenceEquals(editorial, _synopsisEditorial)) return;
        if (_synopsisEditorial is { } previous)
        {
            previous.Overview.IsTextTrimmedChanged -= OnSynopsisTrimmedChanged;
            previous.OverviewButton.Click -= OnSynopsisClick;
            previous.OverviewButton.PreviewKeyDown -= OnSynopsisPreviewKeyDown;
            previous.OverviewButton.IsTabStop = previous.OverviewButton.IsHitTestVisible = false;
            previous.IsHitTestVisible = false;
        }
        if (_synopsisHero is not null) _synopsisHero.IsHitTestVisible = false;

        _synopsisEditorial = editorial;
        _synopsisHero = hero;
        if (editorial is null) return;

        if (hero is not null) hero.IsHitTestVisible = true;
        editorial.IsHitTestVisible = true;
        editorial.Overview.IsTextTrimmedChanged += OnSynopsisTrimmedChanged;
        editorial.OverviewButton.Click += OnSynopsisClick;
        editorial.OverviewButton.PreviewKeyDown += OnSynopsisPreviewKeyDown;
    }

    private void UpdateSynopsisReader(ItemDetail detail, EpisodeCard? episode, ItemDetail? routedEpisode = null)
    {
        var item = routedEpisode ?? detail;
        _synopsisTitle = episode?.Title ?? (item.Type == "episode" ? item.Subtitle ?? item.Title : item.Title);
        _synopsisText = (episode is null ? item.Overview : episode.Overview) ?? string.Empty;
        // Move focus before compact layout collapses the empty synopsis. For other text the trim event
        // updates the target when XAML lays out the new lines.
        if (string.IsNullOrWhiteSpace(_synopsisText)) RefreshSynopsisFocus();
    }

    private void OnSynopsisTrimmedChanged(TextBlock sender, IsTextTrimmedChangedEventArgs args) => RefreshSynopsisFocus();

    private void RefreshSynopsisFocus()
    {
        if (_synopsisEditorial is not { } editorial) return;
        var button = editorial.OverviewButton;
        var canRead = editorial.Overview.IsTextTrimmed && button.Visibility == Visibility.Visible
            && !string.IsNullOrWhiteSpace(_synopsisText);
        if (!canRead && button.FocusState != FocusState.Unfocused)
            FocusAction(PlayButton, FocusState.Keyboard);
        button.IsTabStop = button.IsHitTestVisible = canRead;
    }

    private void OnSynopsisPreviewKeyDown(object sender, KeyRoutedEventArgs args)
    {
        // In compact Detail the shared hero is a sibling of the page, outside PageScroller's key handler.
        var direction = VerticalDirection(args.Key);
        if (direction != FocusNavigationDirection.None)
        {
            MoveSectionFocus(sender as DependencyObject, direction);
            args.Handled = true;
        }
        else if (SettingsInput.HorizontalStep(args.Key) != 0)
        {
            _focusGeneration++;
            args.Handled = true;
        }
    }

    private void OnSynopsisClick(object sender, RoutedEventArgs args)
    {
        if (!_active || FocusableSynopsis is null || SynopsisReader.IsOpen) return;
        SynopsisReader.ShowReader(_synopsisTitle, _synopsisText);
    }

    private void RestoreSynopsisFocus()
    {
        if (!_active) return;
        if (FocusableSynopsis?.Focus(FocusState.Keyboard) != true)
            FocusAction(PlayButton, FocusState.Keyboard);
    }
}
