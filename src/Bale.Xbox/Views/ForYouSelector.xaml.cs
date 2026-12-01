using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox.Views;

public sealed partial class ForYouSelector : UserControl
{
    public ForYouSelector() => InitializeComponent();

    internal event Action<string>? Selected;

    internal Control EntryTarget => WatchlistRow;

    internal Control[] Rows => [WatchlistRow, FavoritesRow, RecommendationsRow];

    internal bool FocusEntry() => EntryTarget.Focus(FocusState.Programmatic);

    private void OnSelected(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string kind }) Selected?.Invoke(kind);
    }
}
