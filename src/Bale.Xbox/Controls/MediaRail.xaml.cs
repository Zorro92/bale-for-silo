using Bale.Xbox.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox.Controls;

/// <summary>
/// A stationary section header and a horizontal card list. The caller chooses the Skyline list preset and card template.
/// Use the shared browse tile selector when the items include an Explore-All end card.
/// </summary>
public sealed partial class MediaRail : UserControl
{
    private Rail? _navigation;

    public MediaRail() => InitializeComponent();

    internal ListView List => Cards;

    // Home attaches only when a row has cards. Loaded and deferred realization can both reach this control.
    internal Rail Attach()
    {
        if (_navigation is { } navigation) return navigation;
        _navigation = Rail.Attach(Cards);
        Cards.Tag = _navigation;
        return _navigation;
    }

    public string? Title
    {
        get => HeaderTitle.Text;
        set
        {
            HeaderTitle.Text = value ?? string.Empty;
            Header.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    public string? Eyebrow
    {
        get => HeaderEyebrow.Text;
        set
        {
            HeaderEyebrow.Text = value?.ToUpper() ?? string.Empty;
            HeaderEyebrow.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    public Style TitleStyle { get => HeaderTitle.Style; set => HeaderTitle.Style = value; }
    public Style HeaderLayoutStyle { get => Header.Style; set => Header.Style = value; }
    public double HeaderOpacity { get => Header.Opacity; set => Header.Opacity = value; }
    public double HeaderGap
    {
        get => Header.Padding.Bottom;
        set => Header.Padding = new Thickness(0, 0, 0, value);
    }

    public UIElement? LeadingContent { get => Leading.Child; set => Leading.Child = value; }
    public UIElement? EmptyContent { get => Empty.Child; set => Empty.Child = value; }
    public Style ListStyle { get => Cards.Style; set => Cards.Style = value; }
    public Style? SlotListStyle { get; set; }
    public DataTemplate ItemTemplate { get => Cards.ItemTemplate; set => Cards.ItemTemplate = value; }
    public DataTemplateSelector ItemTemplateSelector { get => Cards.ItemTemplateSelector; set => Cards.ItemTemplateSelector = value; }
    public object? ItemsSource { get => Cards.ItemsSource; set => Cards.ItemsSource = value; }
    public Visibility CardsVisibility { get => Cards.Visibility; set => Cards.Visibility = value; }
    public double CardWidth { get => RailLayout.GetCardWidth(Cards); set => RailLayout.SetCardWidth(Cards, value); }
    public double CardHeight { get => RailLayout.GetCardHeight(Cards); set => RailLayout.SetCardHeight(Cards, value); }

    public event ItemClickEventHandler CardClick { add => Cards.ItemClick += value; remove => Cards.ItemClick -= value; }
    public event RoutedEventHandler CardFocused { add => Cards.GotFocus += value; remove => Cards.GotFocus -= value; }
    public event RoutedEventHandler CardBlurred { add => Cards.LostFocus += value; remove => Cards.LostFocus -= value; }
}
