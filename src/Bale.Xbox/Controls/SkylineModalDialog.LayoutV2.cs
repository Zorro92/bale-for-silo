using Bale.Core.Detail;
using Bale.Core.Layout;
using Bale.Xbox.Services;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

namespace Bale.Xbox.Controls;

public sealed partial class SkylineModalDialog
{
    private static readonly SolidColorBrush V2Surface = new(Color.FromArgb(255, 27, 29, 34));
    private static readonly SolidColorBrush V2RestFill = new(Color.FromArgb(26, 255, 255, 255));
    private static readonly SolidColorBrush V2FocusText = new(Color.FromArgb(255, 17, 17, 17));
    private static readonly SolidColorBrush V2DangerLight = new(Color.FromArgb(255, 210, 47, 63));
    private static readonly SolidColorBrush V2DangerDark = new(Color.FromArgb(255, 255, 107, 120));
    private static readonly SolidColorBrush V2Secondary = new(Color.FromArgb(255, 214, 214, 214));
    private static readonly SolidColorBrush V2Tertiary = new(Color.FromArgb(255, 200, 204, 210));
    private static readonly SolidColorBrush V2Quaternary = new(Color.FromArgb(255, 138, 142, 150));

    private void ConfigureV2(Button[] buttons)
    {
        var tokens = LayoutV2.Tokens;
        var setup = new LayoutV2Setup();
        _layoutV2 = setup;
        setup.Remember(ModalLayer, Panel.BackgroundProperty);
        setup.Remember(DialogCard, WidthProperty);
        setup.Remember(DialogSurface, Border.CornerRadiusProperty, Border.BackgroundProperty, Border.BorderThicknessProperty);
        setup.Remember(ShadowMask, Rectangle.RadiusXProperty, Rectangle.RadiusYProperty);
        setup.Remember(DialogContents, MarginProperty, StackPanel.SpacingProperty);
        setup.Remember(DialogHeader, StackPanel.SpacingProperty, HorizontalAlignmentProperty);
        setup.Remember(Actions, MarginProperty);
        setup.Remember(TitleText, TextBlock.FontSizeProperty, TextBlock.LineHeightProperty, TextBlock.FontFamilyProperty);
        setup.Remember(MessageText, TextBlock.FontSizeProperty, TextBlock.LineHeightProperty, TextBlock.FontFamilyProperty,
            TextBlock.ForegroundProperty, TextBlock.TextAlignmentProperty, HorizontalAlignmentProperty, VisibilityProperty);

        ModalLayer.Background = new SolidColorBrush(Colors.Black) { Opacity = LayoutTokens.DialogScrimOpacity };
        DialogCard.Width = tokens.DialogWidth;
        DialogSurface.CornerRadius = new CornerRadius(tokens.DialogRadius);
        DialogSurface.Background = V2Surface;
        DialogSurface.BorderThickness = new Thickness(0);
        ShadowMask.RadiusX = ShadowMask.RadiusY = tokens.DialogRadius;
        DialogContents.Margin = new Thickness(tokens.DialogPadding);
        DialogContents.Spacing = 0;
        // Use a margin so XAML does not reserve space for a collapsed message or custom body.
        DialogHeader.Spacing = 0;
        DialogHeader.HorizontalAlignment = HorizontalAlignment.Stretch;
        setup.Remember(MessageScroller, MarginProperty);
        MessageScroller.Margin = LayoutV2.TopGap(tokens.GapSmall);
        Actions.Margin = LayoutV2.TopGap(tokens.GapLarge);
        TitleText.FontFamily = LayoutV2.Inter;
        TitleText.FontSize = tokens.DialogTitle.Size;
        TitleText.LineHeight = tokens.DialogTitle.LineHeight;
        MessageText.FontFamily = LayoutV2.Inter;
        MessageText.FontSize = tokens.Body.Size;
        MessageText.LineHeight = tokens.Body.LineHeight;
        MessageText.Foreground = V2Tertiary;
        MessageText.HorizontalAlignment = HorizontalAlignment.Center;
        MessageText.TextAlignment = TextAlignment.Left;

        foreach (var button in buttons) ConfigureV2Button(button, setup);
        setup.OnRollback(() => ReaderText.Visibility = Visibility.Collapsed);
    }

    private void ConfigureV2Button(Button button, LayoutV2Setup setup)
    {
        var tokens = LayoutV2.Tokens;
        setup.Remember(button, HeightProperty);
        button.Height = tokens.ButtonHeight;
        var destructive = button == DestructiveButton || button == AdditionalDestructiveButton;
        var label = new TextBlock
        {
            Text = button.Content as string ?? string.Empty,
            TextAlignment = TextAlignment.Center,
            FontWeight = FontWeights.SemiBold,
            Foreground = destructive ? V2DangerDark : LayoutV2.White,
        };
        LayoutV2.CenterButtonLabel(label);
        label.LineHeight = tokens.Body.LineHeight;
        label.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        label.TextWrapping = TextWrapping.Wrap;
        var chrome = LayoutV2.Button(button, V2ButtonTemplateSource.Template, label, tokens.ButtonRadius, V2RestFill,
            new Thickness(tokens.GapSmall, 0, tokens.GapSmall, 0), setup);
        void UpdateAppearance()
        {
            var focused = button.FocusState != FocusState.Unfocused;
            chrome.Background = focused ? LayoutV2.White : V2RestFill;
            label.Foreground = focused ? (destructive ? V2DangerLight : V2FocusText)
                : (destructive ? V2DangerDark : LayoutV2.White);
            chrome.Opacity = button.IsEnabled ? 1 : 0.4;
        }
        void FocusChanged(object sender, RoutedEventArgs args) => UpdateAppearance();
        void EnabledChanged(object sender, DependencyPropertyChangedEventArgs args) => UpdateAppearance();
        button.GotFocus += FocusChanged;
        button.LostFocus += FocusChanged;
        button.IsEnabledChanged += EnabledChanged;
        setup.OnRollback(() =>
        {
            button.GotFocus -= FocusChanged;
            button.LostFocus -= FocusChanged;
            button.IsEnabledChanged -= EnabledChanged;
        });
        UpdateAppearance();
    }

    private void SetV2ReaderContent(SynopsisReaderContent content)
    {
        var tokens = LayoutV2.Tokens;
        MessageText.Visibility = Visibility.Collapsed;
        ReaderText.Visibility = Visibility.Visible;
        SetParagraph(ReaderFacts, content.Facts, V2Quaternary, 0, TextAlignment.Center);
        SetParagraph(ReaderTagline, content.Tagline, V2Secondary, tokens.GapMedium, TextAlignment.Center);
        SetParagraph(ReaderSynopsis, content.Synopsis, LayoutV2.White, tokens.GapSmall, TextAlignment.Left);
        MessageScroller.Visibility = ReaderText.Children.Any(child => child.Visibility == Visibility.Visible)
            ? Visibility.Visible : Visibility.Collapsed;

        void SetParagraph(TextBlock paragraph, string? text, Brush color, double gap, TextAlignment alignment)
        {
            paragraph.Text = text ?? string.Empty;
            paragraph.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
            paragraph.FontFamily = LayoutV2.Inter;
            paragraph.FontSize = tokens.Body.Size;
            paragraph.LineHeight = tokens.Body.LineHeight;
            paragraph.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            paragraph.TextWrapping = TextWrapping.Wrap;
            paragraph.TextAlignment = alignment;
            paragraph.Foreground = color;
            paragraph.Margin = LayoutV2.TopGap(gap);
        }
    }
}
