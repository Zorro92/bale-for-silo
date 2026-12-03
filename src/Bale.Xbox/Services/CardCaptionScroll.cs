using System.Numerics;
using Bale.Core.Layout;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Services;

/// <summary>Scrolls the one focused caption in an independent visual over the original ellipsis.</summary>
internal sealed partial class CardCaptionScroll : IDisposable
{
    private static CardCaptionScroll? _active;

    private readonly ContentControl _item;
    private readonly TextBlock _title;
    private readonly DispatcherTimer _timer = new() { Interval = CaptionScroll.StartDelay };
    private readonly long _textChanged;
    private readonly List<IDisposable> _visuals = new();
    private Canvas? _overlay;
    private Canvas? _capture;
    private Canvas? _strip;
    private CaptionScroll.Motion _motion;
    private Visual? _titleVisual;

    private CardCaptionScroll(ContentControl item, TextBlock title)
    {
        _item = item;
        _title = title;
        _timer.Tick += Start;
        title.SizeChanged += OnSizeChanged;
        title.Unloaded += OnUnloaded;
        _textChanged = title.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) => Restart());
        _timer.Start();
    }

    internal static void FocusChanged(ContentControl item, FrameworkElement root, bool focused)
    {
        if (!focused)
        {
            if (!Rail.HasFocusWithin(item)) Stop(item);
            return;
        }

        if (ReferenceEquals(_active?._item, item) || !Rail.HasFocusWithin(item)) return;
        _active?.Dispose();
        var title = root.FindName("CaptionTitle") as TextBlock ?? root.FindName("TrailerTitle") as TextBlock
            ?? root.FindName("CastName") as TextBlock ?? root.FindName("PersonName") as TextBlock;
        if (title is not null) _active = new(item, title);
    }

    internal static void Stop(ContentControl item)
    {
        if (ReferenceEquals(_active?._item, item)) _active?.Dispose();
    }

    private void OnUnloaded(object sender, RoutedEventArgs args) => Dispose();
    private void OnSizeChanged(object sender, SizeChangedEventArgs args) => Restart();

    private void Restart()
    {
        _timer.Stop();
        RemoveVisuals();
        if (_title.IsLoaded && Rail.HasFocusWithin(_item)) _timer.Start();
    }

    private void Start(object? sender, object args)
    {
        _timer.Stop();
        if (!Rail.HasFocusWithin(_item) || !_title.IsLoaded || !_title.IsTextTrimmed
            || _title.Parent is not Grid host || _title.ActualHeight <= 0) return;
        try
        {
            var first = CopyTitle();
            first.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (CaptionScroll.Measure(first.DesiredSize.Width, _title.ActualWidth) is not { } motion) return;
            _motion = motion;

            var width = _title.ActualWidth;
            var height = _title.ActualHeight;
            var origin = _title.TransformToVisual(host).TransformPoint(new Point(0, 0));
            _strip = new Canvas { Width = width, Height = height, UseLayoutRounding = false };
            _strip.Children.Add(first);
            var second = CopyTitle();
            Canvas.SetLeft(second, motion.RepeatOffset);
            _strip.Children.Add(second);
            var baseline = Math.Max(0, (height - first.DesiredSize.Height) / 2);
            Canvas.SetTop(first, baseline);
            Canvas.SetTop(second, baseline);
            _capture = new Canvas { Width = width, Height = height, UseLayoutRounding = false };
            _capture.Children.Add(_strip);

            // The offscreen source is clipped by its parent. The compositor samples the source's own visual tree.
            var staging = new Canvas { Width = width, Height = height, Clip = new RectangleGeometry { Rect = new Rect(0, 0, 0, 0) } };
            staging.Children.Add(_capture);
            _overlay = new Canvas { IsHitTestVisible = false, UseLayoutRounding = false };
            _overlay.Children.Add(staging);
            host.Children.Add(_overlay);
            Canvas.SetLeft(staging, origin.X);
            Canvas.SetTop(staging, origin.Y);
            _overlay.Loaded += Show;
        }
        catch (Exception ex)
        {
            RemoveVisuals();
            Log.Error("Card caption scroll", ex);
        }
    }

    private void Show(object sender, RoutedEventArgs args)
    {
        if (_overlay is not { } overlay || _capture is not { } capture || _strip is not { } strip) return;
        overlay.Loaded -= Show;
        if (!Rail.HasFocusWithin(_item))
        {
            Dispose();
            return;
        }
        try
        {
            var source = ElementCompositionPreview.GetElementVisual(capture);
            var compositor = source.Compositor;
            var width = (float)capture.Width;
            var height = (float)capture.Height;
            var surface = Own(compositor.CreateVisualSurface());
            surface.SourceVisual = source;
            surface.SourceSize = new Vector2(width, height);

            var fade = Own(compositor.CreateLinearGradientBrush());
            fade.StartPoint = Vector2.Zero;
            fade.EndPoint = Vector2.UnitX;
            var edge = Math.Min(0.5f, (float)CaptionScroll.Fade / width);
            foreach (var (offset, color) in new[] { (0f, Colors.Transparent), (edge, Colors.White),
                (1 - edge, Colors.White), (1f, Colors.Transparent) })
                fade.ColorStops.Add(Own(compositor.CreateColorGradientStop(offset, color)));

            var brush = Own(compositor.CreateMaskBrush());
            brush.Source = Own(compositor.CreateSurfaceBrush(surface));
            brush.Mask = fade;
            var output = Own(compositor.CreateSpriteVisual());
            output.Size = new Vector2(width, height);
            output.Offset = new Vector3((float)_title.TransformToVisual(overlay).TransformPoint(new Point(0, 0)).X,
                (float)_title.TransformToVisual(overlay).TransformPoint(new Point(0, 0)).Y, 0);
            output.Brush = brush;
            ElementCompositionPreview.SetElementChildVisual(overlay, output);

            ElementCompositionPreview.SetIsTranslationEnabled(strip, true);
            using var animation = compositor.CreateScalarKeyFrameAnimation();
            using var linear = compositor.CreateLinearEasingFunction();
            animation.Duration = _motion.Duration;
            animation.IterationBehavior = AnimationIterationBehavior.Forever;
            animation.InsertKeyFrame(0, 0, linear);
            animation.InsertKeyFrame((float)(_motion.AtEnd / _motion.Duration), -(float)_motion.Overflow, linear);
            animation.InsertKeyFrame((float)(_motion.AfterRest / _motion.Duration), -(float)_motion.Overflow, linear);
            animation.InsertKeyFrame(1, -(float)_motion.RepeatOffset, linear);
            ElementCompositionPreview.GetElementVisual(strip).Properties.StartAnimation("Translation.X", animation);
            _titleVisual = ElementCompositionPreview.GetElementVisual(_title);
            _titleVisual.IsVisible = false;
        }
        catch (Exception ex)
        {
            RemoveVisuals();
            Log.Error("Card caption scroll", ex);
        }
    }

    private T Own<T>(T resource) where T : IDisposable
    {
        _visuals.Add(resource);
        return resource;
    }

    private TextBlock CopyTitle() => new()
    {
        Text = _title.Text,
        FontFamily = _title.FontFamily,
        FontSize = _title.FontSize,
        FontWeight = _title.FontWeight,
        FontStyle = _title.FontStyle,
        FontStretch = _title.FontStretch,
        CharacterSpacing = _title.CharacterSpacing,
        LineHeight = _title.LineHeight,
        LineStackingStrategy = _title.LineStackingStrategy,
        TextLineBounds = _title.TextLineBounds,
        Foreground = _title.Foreground,
        IsTextScaleFactorEnabled = _title.IsTextScaleFactorEnabled,
        FlowDirection = _title.FlowDirection,
        Language = _title.Language,
        TextWrapping = TextWrapping.NoWrap,
        TextTrimming = TextTrimming.None,
    };

    private void RemoveVisuals()
    {
        if (_titleVisual is { } original) original.IsVisible = true;
        _titleVisual = null;
        if (_overlay is { } overlay)
        {
            overlay.Loaded -= Show;
            ElementCompositionPreview.SetElementChildVisual(overlay, null);
            if (overlay.Parent is Panel parent) parent.Children.Remove(overlay);
        }
        for (var index = _visuals.Count - 1; index >= 0; index--) _visuals[index].Dispose();
        _visuals.Clear();
        _overlay = null;
        _capture = null;
        _strip = null;
    }

    public void Dispose()
    {
        _timer.Stop();
        _timer.Tick -= Start;
        _title.SizeChanged -= OnSizeChanged;
        _title.Unloaded -= OnUnloaded;
        _title.UnregisterPropertyChangedCallback(TextBlock.TextProperty, _textChanged);
        if (ReferenceEquals(_active, this)) _active = null;
        RemoveVisuals();
    }
}
