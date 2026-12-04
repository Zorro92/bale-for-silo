using Bale.Xbox.Services;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox;

public sealed partial class CatalogGridPage
{
#if DEBUG_SERVER
    internal MediaGrid DebugGrid => _grid;
    internal FrameworkElement DebugGridTitle => PageTitle;
    internal FrameworkElement? DebugEmptyMessage => EmptyState.MessageBlock;
#endif

    private readonly TextBlock _alignedCount = new() { Visibility = Visibility.Collapsed };

    private void ConfigureAlignedGrid()
    {
        var tokens = LayoutV2.Tokens;
        UseLayoutRounding = false;
        _grid.UseAlignedRows();

        var titleLine = new Grid
        {
            Height = tokens.PageTitle.LineHeight,
            ColumnSpacing = tokens.GapMedium,
            Margin = new Thickness(0, tokens.GridTitleLine.Top, tokens.GapMedium, 0),
        };
        titleLine.ColumnDefinitions.Add(new ColumnDefinition());
        titleLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var controls = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = tokens.GapSmall,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(controls, 1);

        CatalogHeader.Children.Clear();
        LayoutV2.TextLine(PageTitle, tokens.PageTitle);
        PageTitle.FontFamily = LayoutV2.Inter;
        PageTitle.FontWeight = FontWeights.Bold;
        PageTitle.Margin = new Thickness(0);
        var title = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            ColumnSpacing = tokens.GapMedium,
        };
        title.ColumnDefinitions.Add(new ColumnDefinition());
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        LayoutV2.TextLine(_alignedCount, tokens.Body);
        _alignedCount.FontFamily = LayoutV2.Inter;
        _alignedCount.Foreground = LayoutV2.CaptionColor;
        _alignedCount.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_alignedCount, 1);
        title.Children.Add(PageTitle);
        title.Children.Add(_alignedCount);
        titleLine.Children.Add(title);

        ToolbarSlot.Margin = new Thickness(0);
        PersonalMediaKinds.Margin = new Thickness(0);
        foreach (var button in new[] { PersonalMovies, PersonalTvShows })
            LayoutV2.SizePill(button);
        PersonalMediaKinds.Loaded += (_, _) =>
        {
            if (PersonalMediaKinds.ItemsPanelRoot is StackPanel panel) panel.Spacing = tokens.GapSmall;
        };
        controls.Children.Add(PersonalMediaKinds);
        controls.Children.Add(ToolbarSlot);
        titleLine.Children.Add(controls);

        // The fallback note uses the gap before the title without moving the title or the art lines.
        PersonalInlineHeader.Children.Remove(SavedListCaption);
        LayoutV2.TextLine(SavedListCaption, tokens.Caption);
        SavedListCaption.FontFamily = LayoutV2.Inter;
        SavedListCaption.Foreground = LayoutV2.CaptionColor;
        SavedListCaption.VerticalAlignment = VerticalAlignment.Top;
        SavedListCaption.Margin = LayoutV2.TopGap(tokens.GridTitleLine.Top - tokens.GapSmall - tokens.Caption.LineHeight);

        var header = new Grid { Height = MediaGrid.AlignedSlotsTop };
        header.Children.Add(titleLine);
        titleLine.VerticalAlignment = VerticalAlignment.Top;
        header.Children.Add(SavedListCaption);
        Cards.Header = header;
    }

    private void ShowSavedListCaption(bool show)
    {
        if (LayoutV2.Enabled) SavedListCaption.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        else VisualStateManager.GoToState(this, show ? "SavedListFallback" : "NoSavedListCaption", false);
    }
}
