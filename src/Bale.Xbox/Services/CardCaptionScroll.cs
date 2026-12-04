using Bale.Core.Layout;
using Windows.Foundation;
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

    /// <summary>The clip box the scrolling copies move in (the caption's own box); bale-debug.sh layout-check measures it.</summary>
    internal const string ClipName = "CaptionScrollClip";

    private readonly ContentControl _item;
    private readonly TextBlock _title;
    private readonly DispatcherTimer _timer = new() { Interval = CaptionScroll.StartDelay };
    private readonly long _textChanged;
    private Canvas? _overlay;
    private bool _hasRendering;
    private int _unarrangedFrames;
    private Canvas? _strip;
    private CaptionScroll.Motion _motion;
    private Visual? _stripVisual;
    private RectangleGeometry? _originalClip;
    private bool _originalHidden;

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

        if (ReferenceEquals(_active?._item, item)) { Note("skip already-focused"); return; }
        if (!Rail.HasFocusWithin(item)) { Note("skip stale-focus"); return; }
        _active?.Dispose();
        var title = root.FindName("CaptionTitle") as TextBlock ?? root.FindName("TrailerTitle") as TextBlock
            ?? root.FindName("CastName") as TextBlock ?? root.FindName("PersonName") as TextBlock;
        if (title is not null) _active = new(item, title);
        else Note("skip no-title");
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
        else Note("skip restart-offscreen");
    }

    private void Start(object? sender, object args)
    {
        _timer.Stop();
        if (!Rail.HasFocusWithin(_item) || !_title.IsLoaded) { Note("skip no-live-focus"); return; }
        if (!_title.IsTextTrimmed) { Note("skip fits"); return; }
        if (_title.Parent is not Grid host || _title.ActualHeight <= 0) { Note("skip no-caption-box"); return; }
        try
        {
            var first = CopyTitle();
            first.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            if (CaptionScroll.Measure(first.DesiredSize.Width, _title.ActualWidth) is not { } motion)
            {
                Note("skip measured-title-fits");
                return;
            }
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
            var clip = new Canvas { Name = ClipName, Width = width, Height = height,
                Clip = new RectangleGeometry { Rect = new Rect(0, 0, width, height) } };
            clip.Children.Add(_strip);
            _overlay = new Canvas { IsHitTestVisible = false, UseLayoutRounding = false, Opacity = 0 };
            _overlay.Children.Add(clip);
            Canvas.SetLeft(clip, origin.X);
            Canvas.SetTop(clip, origin.Y);
            host.Children.Add(_overlay);
            _unarrangedFrames = 0;
            Windows.UI.Xaml.Media.CompositionTarget.Rendering += OnRendering;
            _hasRendering = true;
            Note("start staged");
        }
        catch (Exception ex)
        {
            RemoveVisuals();
            Note("stop staging-error");
            Log.Error("Card caption scroll", ex);
        }
    }

    // Wait for layout, then switch from the original to the replacement in one render pass.
    private void OnRendering(object? sender, object args)
    {
        if (_overlay is not { } overlay || _strip is not { } strip || !_title.IsLoaded
            || !ReferenceEquals(_title.Parent, overlay.Parent) || !Rail.HasFocusWithin(_item))
        {
            Note("stop stale-render");
            Dispose();
            return;
        }
        if (!strip.IsLoaded || strip.ActualWidth <= 0 || strip.ActualHeight <= 0)
        {
            Note("skip unarranged-strip");
            if (++_unarrangedFrames >= 3) Dispose();
            return;
        }
        DetachRendering();
        try
        {
            var visual = ElementCompositionPreview.GetElementVisual(strip);
            ElementCompositionPreview.SetIsTranslationEnabled(strip, true);
            var compositor = visual.Compositor;
            using var animation = compositor.CreateScalarKeyFrameAnimation();
            using var linear = compositor.CreateLinearEasingFunction();
            animation.Duration = _motion.Duration;
            animation.IterationBehavior = AnimationIterationBehavior.Forever;
            animation.InsertKeyFrame(0, 0, linear);
            animation.InsertKeyFrame((float)(_motion.AtEnd / _motion.Duration), -(float)_motion.Overflow, linear);
            animation.InsertKeyFrame((float)(_motion.AfterRest / _motion.Duration), -(float)_motion.Overflow, linear);
            animation.InsertKeyFrame(1, -(float)_motion.RepeatOffset, linear);
            visual.Properties.StartAnimation("Translation.X", animation);
            _stripVisual = visual;
            // The static title owns the line box and may have an OpacityTransition. A XAML clip
            // keeps that box intact and avoids asking Composition for the title's visual.
            _originalClip = _title.Clip;
            _title.Clip = new RectangleGeometry { Rect = new Rect(0, 0, 0, 0) };
            _originalHidden = true;
            overlay.Opacity = 1;
            Note("start scrolling");
        }
        catch (Exception ex)
        {
            RemoveVisuals();
            Note("stop animation-error");
            Log.Error("Card caption scroll", ex);
        }
    }

    private void DetachRendering()
    {
        if (!_hasRendering) return;
        Windows.UI.Xaml.Media.CompositionTarget.Rendering -= OnRendering;
        _hasRendering = false;
    }

    private static void Note(string detail)
    {
#if DEBUG_SERVER
        DebugNavigationHistory.Shared.Add("caption", detail);
#endif
    }

#if DEBUG_SERVER
    internal static bool IsReplacing(TextBlock title) =>
        _active is { _originalHidden: true } active && ReferenceEquals(active._title, title);

    internal static string DebugState(TextBlock title)
    {
        if (_active is not { } active || !ReferenceEquals(active._title, title)) return "static";
        if (active._originalHidden && active._strip?.Children[0] is TextBlock copy)
        {
            var color = copy.Foreground is SolidColorBrush brush ? brush.Color.ToString() : "unknown";
            return $"scrolling copy={color}";
        }
        if (active._overlay is not null) return "staged";
        return active._timer.IsEnabled ? "waiting" : "static";
    }
#endif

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
        DetachRendering();
        if (_originalHidden)
        {
            _title.Clip = _originalClip;
            _originalClip = null;
            _originalHidden = false;
        }
        if (_overlay is { Parent: Panel parent } overlay)
        {
            parent.Children.Remove(overlay);
            Note("stop removed-strip");
        }
        _overlay = null;
        _strip = null;
        var visual = _stripVisual;
        _stripVisual = null;
        visual?.Properties.StopAnimation("Translation.X");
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
