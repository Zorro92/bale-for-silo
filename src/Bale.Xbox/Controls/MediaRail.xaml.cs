using System.Globalization;
using System.Numerics;
using Bale.Core.Browse;
using Bale.Core.Layout;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Xaml.Hosting;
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

    private RailSlotLayout? _v2Slots;
    private Style? _v2ItemStyle;
    private CompositionVisualSurface? _peekSurface;
    private SpriteVisual? _peek;

    public MediaRail() => InitializeComponent();

    internal void UseLayoutV2(RailSlotLayout slots, CardSlots geometry, bool hasHeading = true, LayoutV2Setup? setup = null)
    {
        var firstConfiguration = _v2Slots is null;
        var tokens = LayoutV2.Tokens;
        setup?.Remember(this, UseLayoutRoundingProperty);
        setup?.Remember(Cards, UseLayoutRoundingProperty, RailLayout.IsEnabledProperty, RailLayout.CardWidthProperty,
            RailLayout.CardHeightProperty, Control.PaddingProperty, MarginProperty, ItemsControl.ItemContainerStyleProperty);
        if (hasHeading)
        {
            setup?.Remember(Header, MarginProperty, StackPanel.PaddingProperty);
            setup?.Remember(Leading, VisibilityProperty);
        }

        setup?.OnRollback(() => _v2Slots = null);
        _v2Slots = slots;
        UseLayoutRounding = Cards.UseLayoutRounding = false;
        RailLayout.SetIsEnabled(Cards, false);
        CardWidth = slots.CardWidth;
        CardHeight = slots.CardHeight;
        Cards.Padding = new Thickness(slots.SideInset, tokens.FocusReach, slots.TrailingInset, 0);
        Cards.Margin = new Thickness(0);
        if (hasHeading)
        {
            Header.Margin = new Thickness(tokens.ContentLeft, 0, tokens.Platform.Width - tokens.ContentRight, 0);
            HeaderGap = tokens.RowHeaderToViewport;
            Leading.Visibility = Visibility.Collapsed;
            LayoutV2.TextLine(HeaderTitle, tokens.Heading, setup);
        }

        _v2ItemStyle ??= new Style(typeof(ListViewItem))
        {
            BasedOn = Cards.ItemContainerStyle,
        };
        if (firstConfiguration)
        {
            _v2ItemStyle.Setters.Add(new Setter(MarginProperty, new Thickness(0, 0, slots.Gap, 0)));
            void FadeOnLoad(object sender, RoutedEventArgs args) => ApplyRowFade(geometry.Fade);
            void FadeOnSizeChanged(object sender, SizeChangedEventArgs args) => ApplyRowFade(geometry.Fade);
            void StopFade(object sender, RoutedEventArgs args) => ReleaseRowFade();
            setup?.OnRollback(() =>
            {
                Cards.ContainerContentChanging -= PrepareV2Container;
                Loaded -= FadeOnLoad;
                Unloaded -= StopFade;
                CardViewport.SizeChanged -= FadeOnSizeChanged;
                _v2ItemStyle = null;
            });
            Cards.ContainerContentChanging += PrepareV2Container;
            Loaded += FadeOnLoad;
            Unloaded += StopFade;
            CardViewport.SizeChanged += FadeOnSizeChanged;
        }
        Cards.ItemContainerStyle = _v2ItemStyle;

        // A deferred Home row can attach after the first containers were prepared by XAML.
        for (var i = 0; i < Cards.Items.Count; i++)
        {
            if (Cards.ContainerFromIndex(i) is ContentControl { ContentTemplateRoot: FrameworkElement root })
                LayoutV2.PrepareCard(root, slots);
        }
        if (IsLoaded) ApplyRowFade(geometry.Fade);
    }

    private void PrepareV2Container(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        if (args.InRecycleQueue || _v2Slots is not { } slots) return;
        if (args.ItemContainer.ContentTemplateRoot is FrameworkElement root)
            LayoutV2.PrepareCard(root, slots);
        else if (args.Phase == 0)
            args.RegisterUpdateCallback(PrepareV2Container);
    }

    private void ApplyRowFade(RowEndFade fade)
    {
        if (!IsLoaded || CardViewport.ActualHeight <= 0 || CardViewport.ActualWidth <= fade.FadeStart) return;
        var viewport = ElementCompositionPreview.GetElementVisual(CardViewport);
        if (_peekSurface is null)
        {
            // Clip the parent so the scroll viewport still measures at full width. A live capture of the
            // unclipped child supplies the same scrolling card in the gutter, with a true alpha fade.
            var compositor = viewport.Compositor;
            _peekSurface = compositor.CreateVisualSurface();
            _peekSurface.SourceVisual = ElementCompositionPreview.GetElementVisual(Cards);
            var mask = compositor.CreateLinearGradientBrush();
            mask.EndPoint = Vector2.UnitX;
            mask.ColorStops.Add(compositor.CreateColorGradientStop(0, Color.FromArgb(
                (byte)Math.Round(255 * RowEndFade.StartOpacity), 255, 255, 255)));
            mask.ColorStops.Add(compositor.CreateColorGradientStop(1, Colors.Transparent));
            var brush = compositor.CreateMaskBrush();
            brush.Source = compositor.CreateSurfaceBrush(_peekSurface);
            brush.Mask = mask;
            _peek = compositor.CreateSpriteVisual();
            _peek.Brush = brush;
            ElementCompositionPreview.SetElementChildVisual(CardPeek, _peek);
        }

        viewport.Clip = viewport.Compositor.CreateInsetClip((float)LayoutV2.Tokens.SafeLeft, 0,
            (float)(CardViewport.ActualWidth - fade.FadeStart), 0);
        var size = new Vector2((float)(fade.FadeEnd - fade.FadeStart), (float)CardViewport.ActualHeight);
        _peekSurface.SourceOffset = new Vector2((float)fade.FadeStart, 0);
        _peekSurface.SourceSize = size;
        _peek!.Offset = new Vector3((float)fade.FadeStart, 0, 0);
        _peek.Size = size;
    }

    private void ReleaseRowFade()
    {
        if (_peekSurface is null) return;
        ElementCompositionPreview.SetElementChildVisual(CardPeek, null);
        _peek?.Dispose();
        _peek = null;
        _peekSurface.Dispose();
        _peekSurface = null;
        ElementCompositionPreview.GetElementVisual(CardViewport).Clip = null;
    }

    internal ListView List => Cards;

    internal void SetLayoutV2ItemCount(int itemCount)
    {
        if (_v2Slots is not { } slots) return;
        var showCount = itemCount > slots.VisibleSlots;
        HeaderCount.Visibility = showCount ? Visibility.Visible : Visibility.Collapsed;
        HeaderLine.HorizontalAlignment = showCount ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
        if (!showCount) return;

        var tokens = LayoutV2.Tokens;
        LayoutV2.TextLine(HeaderCount, tokens.Body);
        HeaderCount.Margin = new Thickness(tokens.GapSmall, 0, 0, 0);
        HeaderCount.Text = itemCount.ToString(CultureInfo.CurrentCulture);
    }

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
