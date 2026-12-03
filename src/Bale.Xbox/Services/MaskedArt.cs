using System.Numerics;
using Bale.Core.Layout;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Storage.Streams;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Services;

/// <summary>
/// The marquee art box, drawn with Composition so the image itself fades out (alpha masks), as
/// TvRootHeroBackdrop.kt masks it: transparent at the left edge to fully visible at 68% across, and
/// fully visible down to 58% then transparent at the bottom. Overlays can't do this over a tinted
/// diagonal wash without leaving a visible seam. Start with the packaged mask and replace
/// it with its dithered equivalent at the host's current raster size.
/// </summary>
internal sealed partial class MaskedArt : IDisposable, IUiResource
#if DEBUG_SERVER
    , IDebugArtworkMemory
#endif
{
    // TvRootHeroBackdrop.kt / TvFocusMarqueeModel.kt: first art snaps in, later swaps crossfade
    // for 500 ms with the same easing as the tint. Never hide the outgoing image before decoding.
    private static readonly TimeSpan Fade = TimeSpan.FromMilliseconds(500);

    private readonly FrameworkElement _host;
    private readonly Compositor _compositor;
    private ContainerVisual? _root;
    private static readonly GradientBitmap.Ramp LeftFade = new(Vector2.Zero, Vector2.UnitX,
        [Alpha(0, 0), Alpha(0.68f, 255)]);
    private static readonly GradientBitmap.Ramp MarqueeFade = new(Vector2.Zero, Vector2.UnitY,
        [Alpha(0.58f, 255), Alpha(1, 0)]);
    // The existing Detail mask has a three-segment bottom fade, transparent by 90%.
    private static readonly GradientBitmap.Ramp DetailFade = new(Vector2.Zero, Vector2.UnitY,
        [Alpha(0.38f, 255), Alpha(0.52f, 224), Alpha(0.68f, 148), Alpha(0.90f, 0)]);

#if DEBUG_SERVER
    // Debug preview ("detail-scrim=art", owner 2026-12-01): full-bleed 960x540 Detail art with an
    // elliptical scrim anchored behind the hero text block (center 0.24, 0.39 ≈ 230x211 epx;
    // semi-axes 0.62, 0.39 ≈ 595x211 epx) multiplied by the existing bottom fade into the rails.
    // Lower mask alpha reveals more of the dark tinted Wash:
    // - Top band (y = 0..30) and upper-right: 73-100% artwork (eliminates the top-left dark slab).
    // - Hero text core (title mid, metadata, synopsis, credit, VERSION/AUDIO/SUBTITLES, actions):
    //   3-15% artwork (keeps >= 7:1 contrast on pure white sky; >= 4.6:1 at top of 2-line title,
    //   which also carries UiShadow). Dark backdrops keep atmospheric upper-frame detail intact.
    // - Bottom fade: same screen-Y stops as DetailFade on 378 epx (144, 197, 257, 340 epx / 540),
    //   reaching 0% artwork before the rails start.
    private static readonly GradientBitmap.Ramp DetailArtEllipse = new(new Vector2(0.24f, 0.39f), new Vector2(0.62f, 0.39f),
        [Alpha(0.00f, 0), Alpha(0.45f, 15), Alpha(0.68f, 61), Alpha(0.86f, 166), Alpha(1.00f, 255)]);
    private static readonly GradientBitmap.Ramp DetailArtBottomFade = new(Vector2.Zero, Vector2.UnitY,
        [Alpha(0.266f, 255), Alpha(0.364f, 224), Alpha(0.476f, 148), Alpha(0.630f, 0)]);
#endif

    private static GradientBitmap.Stop Alpha(float offset, byte alpha) =>
        new(offset, Color.FromArgb(alpha, 255, 255, 255));

    private readonly Uri _maskUri;
    private readonly GradientBitmap.Mode _maskMode;
    private readonly GradientBitmap.Ramp _primaryFade;
    private readonly GradientBitmap.Ramp _verticalFade;
    private readonly XamlRoot? _xamlRoot;
    private CancellationTokenSource? _maskLoading;
    private (int Width, int Height) _maskSize;
    private LoadedImageSurface? _maskSurface;
    private CompositionSurfaceBrush? _mask;
    private CubicBezierEasingFunction? _easing;
    private readonly List<ArtLayer> _retiring = new();
    private ArtLayer? _current;
    private LoadedImageSurface? _pendingSurface;
    private InMemoryRandomAccessStream? _pendingStream;
    private CancellationTokenSource? _loading;
    private Uri? _requested;
    private int _request;
    private bool _hasDisplayedArtwork;
    private bool _disposed;

    public MaskedArt(FrameworkElement host, bool detail = false, LayoutTokens? layoutV2 = null)
    {
        _host = host;
#if DEBUG_SERVER
        _debugDetail = detail;
#endif
        _compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
        _maskUri = new Uri(detail ? "ms-appx:///Assets/ArtMaskDetail.png" : "ms-appx:///Assets/ArtMask.png");
        if (layoutV2 is { } tokens)
        {
            var backdrop = tokens.Backdrop;
            float X(double x) => (float)((x - tokens.BackdropLeft) / tokens.BackdropWidth);
            float Y(double y) => (float)(y / backdrop.Height);
            _maskMode = GradientBitmap.Mode.Mask;
            _primaryFade = new(Vector2.Zero, Vector2.UnitX,
                [Alpha(0, 0), Alpha(X(backdrop.MiddleScrimX), 102), Alpha(X(backdrop.ClearFromX), 255)]);
            _verticalFade = new(Vector2.Zero, Vector2.UnitY,
                [Alpha(Y(backdrop.ClearThroughY), 255), Alpha(Y(backdrop.RowScrimY), 38), Alpha(1, 0)]);
        }
#if DEBUG_SERVER
        else if (detail && DebugLayoutPreview.UseArtDetailScrim)
        {
            _maskMode = GradientBitmap.Mode.RadialMask;
            _primaryFade = DetailArtEllipse;
            _verticalFade = DetailArtBottomFade;
        }
#endif
        else
        {
            _maskMode = GradientBitmap.Mode.Mask;
            _primaryFade = LeftFade;
            _verticalFade = detail ? DetailFade : MarqueeFade;
        }
        UiResidency.Register(host, this);
        host.SizeChanged += OnSizeChanged;
        _xamlRoot = host.XamlRoot;
        if (_xamlRoot is not null) _xamlRoot.Changed += OnRootChanged;
    }

    // LoadedImageSurface's desiredMaxSize is in DIPs, just like the XAML host. The API applies
    // rasterization scale; don't multiply by two again. Never start a full-source decode at size 0.
    private void OnSizeChanged(object sender, SizeChangedEventArgs args)
    {
        Restore();
        UpdateMaskSize();
    }

    private void OnRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) => UpdateMaskSize();

    private Size DecodeSize => new(Math.Max(1, _host.ActualWidth), Math.Max(1, _host.ActualHeight));

    private void CreateVisuals()
    {
        if (_root is not null) return;
        _easing = _compositor.CreateCubicBezierEasingFunction(new Vector2(0.42f, 0), new Vector2(0.58f, 1));
        _maskSurface = LoadedImageSurface.StartLoadFromUri(_maskUri, DecodeSize);
#if DEBUG_SERVER
        _maskSurface.LoadCompleted += static (_, _) => UiResidency.ArtworkChanged();
        DebugUiMemory.State.Count(DebugUiCounter.SurfaceCreated);
        DebugUiMemory.State.Count(DebugUiCounter.ArtGraphCreated);
#endif
        _mask = _compositor.CreateSurfaceBrush(_maskSurface);
        _mask.Stretch = CompositionStretch.Fill;
        _root = _compositor.CreateContainerVisual();
        _root.RelativeSizeAdjustment = Vector2.One;
        ElementCompositionPreview.SetElementChildVisual(_host, _root);
        UpdateMaskSize();
    }

    private void UpdateMaskSize()
    {
        if (_mask is null || UiResidency.IsSuppressed) return;
        var size = GradientBitmap.PixelSize(_host);
        if (_maskSize == size || _maskLoading is not null || size.Width == 0 || size.Height == 0) return;
        _maskSize = size;
        var pending = _maskLoading = new();
        _ = LoadMaskAsync(size, pending);
    }

    private async Task LoadMaskAsync((int Width, int Height) size, CancellationTokenSource pending)
    {
        LoadedImageSurface? surface = null;
        try
        {
            surface = await GradientBitmap.LoadAsync(size.Width, size.Height, _maskMode,
                _primaryFade, _verticalFade, pending.Token);
            if (surface is null || pending.IsCancellationRequested || UiResidency.IsSuppressed
                || _mask is not { } mask || size != GradientBitmap.PixelSize(_host)) return;

            var previous = _maskSurface;
            mask.BitmapInterpolationMode = CompositionBitmapInterpolationMode.NearestNeighbor;
            mask.Surface = surface;
            _maskSurface = surface;
            surface = null;
#if DEBUG_SERVER
            DebugUiMemory.State.Count(DebugUiCounter.SurfaceCreated);
            UiResidency.ArtworkChanged();
#endif
            if (previous is not null) DisposeSurface(previous);
        }
        catch (OperationCanceledException) when (pending.IsCancellationRequested) { }
        catch (Exception ex) { Log.Error("Artwork mask bitmap", ex); }
        finally
        {
            surface?.Dispose();
            _maskLoading = null;
            pending.Dispose();
            UpdateMaskSize();
        }
    }

    public UiResourceCounts Registration => new(Surfaces: 1);
    public UiResourceCounts Resident => new(Surfaces:
        (_maskSurface is null ? 0 : 1) + (_pendingSurface is null ? 0 : 1)
        + (_current is null ? 0 : 1) + _retiring.Count);

#if DEBUG_SERVER
    public long EstimatedDecodedBytes
    {
        get
        {
            var bytes = SurfaceBytes(_maskSurface) + SurfaceBytes(_pendingSurface) + (_current?.EstimatedDecodedBytes ?? 0);
            foreach (var layer in _retiring) bytes += layer.EstimatedDecodedBytes;
            return bytes;
        }
    }

    private static long SurfaceBytes(LoadedImageSurface? surface) => surface is null ? 0
        : DebugArtworkMemory.Pixels(surface.DecodedPhysicalSize.Width, surface.DecodedPhysicalSize.Height);
#endif

    public UiResourceCounts Restore()
    {
        if (_disposed || UiResidency.IsSuppressed || !_host.IsLoaded || _root is not null
            || _requested is null || _host.ActualWidth <= 0 || _host.ActualHeight <= 0) return default;
        CreateVisuals();
        BeginShow(_requested, ++_request);
        return new(Surfaces: 1); // mask created; backdrop decode follows asynchronously
    }

    public void Show(Uri image)
    {
        if (_disposed) return;
        // A quiet refresh re-signs unchanged art (the signature rotates in the query; a new revision has a new path):
        // keep the shown image, no second decode or crossfade, and restore later from the newest URL.
        var sameImage = ArtworkIdentity.SameSource(image, _requested);
#if DEBUG_SERVER
        if (sameImage && !Equals(image, _requested)) DebugUiMemory.State.Count(DebugUiCounter.BackdropResigned);
        // "art-reuse=off" brings back the full signed-URL comparison for a console A/B (docs/ui-memory.md).
        if (!DebugReentry.Switches.Enabled("art-reuse")) sameImage = Equals(image, _requested);
#endif
        if (sameImage)
        {
            _requested = image;
            return;
        }

#if DEBUG_SERVER
        DebugUiMemory.State.Count(DebugUiCounter.BackdropShow);
#endif
        _requested = image;
        var request = ++_request;
        ClearPending();
        if (UiResidency.IsSuppressed || !_host.IsLoaded || _host.ActualWidth <= 0 || _host.ActualHeight <= 0) return;
        CreateVisuals();
        BeginShow(image, request);
    }

#if DEBUG_SERVER
    /// <summary>Detail art: its backdrop counts in the DetailOpen breakdown.</summary>
    private readonly bool _debugDetail;
#endif

    private void BeginShow(Uri image, int request)
    {
#if DEBUG_SERVER
        if (_debugDetail) DebugDetailOpenTiming.Shared.ArtRequested(logo: false);
#endif
        _loading?.Cancel();
        _loading?.Dispose();
        _loading = new();
        _ = ShowAsync(image, request, _loading.Token);
    }

    private async Task ShowAsync(Uri image, int request, CancellationToken cancellation)
    {
        InMemoryRandomAccessStream? stream = null;
#if DEBUG_SERVER
        var stats = DebugArtworkLoads.Current;
#endif
        try
        {
            // The artwork cache shares bytes with the tint sampler. Composition won't load an
            // ms-appdata URI here, but a stream decodes fine. Keep it alive until LoadCompleted.
            // The shared download may outlive this page; its continuation must not own our host.
            var bytes = await Artwork.ReadAsync(image).WaitAsync(cancellation);
            if (_disposed || UiResidency.IsSuppressed || request != _request)
            {
                return;
            }

            LoadedImageSurface surface;
            if (bytes is null)
            {
                surface = LoadedImageSurface.StartLoadFromUri(image, DecodeSize);
            }
            else
            {
                stream = new InMemoryRandomAccessStream();
                await stream.WriteAsync(bytes.AsBuffer()).AsTask(cancellation);
                stream.Seek(0);
                if (_disposed || UiResidency.IsSuppressed || request != _request)
                {
                    stream.Dispose();
                    return;
                }

                surface = LoadedImageSurface.StartLoadFromStream(stream, DecodeSize);
            }

#if DEBUG_SERVER
            DebugUiMemory.State.Count(DebugUiCounter.SurfaceCreated);
            stats?.DecodeKind("backdrop", null);
#endif
            _pendingStream = stream;
            _pendingSurface = surface;
            surface.LoadCompleted += OnLoadCompleted;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { stream?.Dispose(); }
        catch (Exception ex)
        {
            stream?.Dispose();
            Log.Error("Art source", ex);
        }
    }

    private void OnLoadCompleted(LoadedImageSurface sender, LoadedImageSourceLoadCompletedEventArgs e)
    {
        if (!ReferenceEquals(sender, _pendingSurface))
        {
            return;
        }

        sender.LoadCompleted -= OnLoadCompleted;
        _pendingSurface = null;
        _pendingStream?.Dispose();
        _pendingStream = null;
#if DEBUG_SERVER
        UiResidency.ArtworkChanged();
        // Drawn or failed: either way the first screen's backdrop has settled.
        if (_debugDetail) DebugDetailOpenTiming.Shared.MarkArt(logo: false);
#endif
        if (_disposed || UiResidency.IsSuppressed || _root is null || _mask is null
            || e.Status != LoadedImageSourceLoadStatus.Success)
        {
            Log.Info($"Art failed to load ({e.Status})");
            DisposeSurface(sender);
            return;
        }

        var incoming = new ArtLayer(_compositor, sender, _mask);
        _root.Children.InsertAtTop(incoming.Visual);
        var outgoing = _current;
        _current = incoming;
        if (_hasDisplayedArtwork)
        {
            Animate(incoming.Visual, 1);
        }
        else
        {
            incoming.Visual.Opacity = 1;
            _hasDisplayedArtwork = true;
        }

        if (outgoing is not null)
        {
            Retire(outgoing);
        }
    }

    public void Hide()
    {
        _requested = null;
        _request++;
        ClearPending();
        if (_current is { } outgoing)
        {
            _current = null;
            Retire(outgoing);
        }
    }

    private void ClearPending()
    {
        _loading?.Cancel();
        _loading?.Dispose();
        _loading = null;
        if (_pendingSurface is { } surface)
        {
            surface.LoadCompleted -= OnLoadCompleted;
            DisposeSurface(surface);
            _pendingSurface = null;
        }

        _pendingStream?.Dispose();
        _pendingStream = null;
    }

    private void Animate(Visual visual, float opacity)
    {
        var animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.InsertExpressionKeyFrame(0, "this.StartingValue");
        animation.InsertKeyFrame(1, opacity, _easing);
        animation.Duration = Fade;
        visual.StartAnimation(nameof(Visual.Opacity), animation);
        animation.Dispose();
    }

    private void Retire(ArtLayer layer)
    {
        _retiring.Add(layer);
        var root = _root!;
        var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        layer.SetRetirement(batch, (_, _) =>
        {
            // A page can unload before this fade finishes; Dispose already clears those layers.
            if (_retiring.Remove(layer))
            {
                root.Children.Remove(layer.Visual);
                layer.Dispose();
#if DEBUG_SERVER
                UiResidency.ArtworkChanged();
#endif
            }
        });
        Animate(layer.Visual, 0);
        batch.End();
    }

    public UiResourceCounts Release()
    {
        var released = Resident;
        _request++;
        ClearPending();
        _maskSize = default;
        _maskLoading?.Cancel();
        if (_root is not null)
        {
            ElementCompositionPreview.SetElementChildVisual(_host, null);
            _root.Children.RemoveAll();
        }
        _current?.Dispose();
        _current = null;
        foreach (var layer in _retiring) layer.Dispose();
        _retiring.Clear();
        _root?.Dispose();
#if DEBUG_SERVER
        if (_root is not null) DebugUiMemory.State.Count(DebugUiCounter.ArtGraphDisposed);
#endif
        _root = null;
        _mask?.Dispose();
        _mask = null;
        if (_maskSurface is not null) DisposeSurface(_maskSurface);
        _maskSurface = null;
        _easing?.Dispose();
        _easing = null;
        _hasDisplayedArtwork = false; // first resume image snaps; subsequent changes still crossfade
        return released;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _host.SizeChanged -= OnSizeChanged;
        if (_xamlRoot is not null) _xamlRoot.Changed -= OnRootChanged;
        Release();
        _requested = null;
        UiResidency.Forget(_host, this);
    }

    private static void DisposeSurface(LoadedImageSurface surface)
    {
        surface.Dispose();
#if DEBUG_SERVER
        DebugUiMemory.State.Count(DebugUiCounter.SurfaceDisposed);
#endif
    }

    private sealed partial class ArtLayer : IDisposable
    {
        private readonly LoadedImageSurface _surface;
        private readonly CompositionSurfaceBrush _image;
        private readonly CompositionMaskBrush _brush;
        private CompositionScopedBatch? _retirement;
        private TypedEventHandler<object, CompositionBatchCompletedEventArgs>? _retired;

        public ArtLayer(Compositor compositor, LoadedImageSurface surface, CompositionSurfaceBrush mask)
        {
            _surface = surface;
            _image = compositor.CreateSurfaceBrush(surface);
            _image.Stretch = CompositionStretch.UniformToFill;
            _image.HorizontalAlignmentRatio = 0.5f;
            _image.VerticalAlignmentRatio = 0.25f;
            _brush = compositor.CreateMaskBrush();
            _brush.Source = _image;
            _brush.Mask = mask;
            Visual = compositor.CreateSpriteVisual();
            Visual.Brush = _brush;
            Visual.Opacity = 0;
            Visual.RelativeSizeAdjustment = Vector2.One;
        }

        public SpriteVisual Visual { get; }
#if DEBUG_SERVER
        internal long EstimatedDecodedBytes => SurfaceBytes(_surface);
#endif

        public void SetRetirement(CompositionScopedBatch batch, TypedEventHandler<object, CompositionBatchCompletedEventArgs> completed)
        {
            _retirement = batch;
            _retired = completed;
            batch.Completed += completed;
        }

        public void Dispose()
        {
            // Stopping/removing a fading visual need not complete its batch. Detach the native
            // callback now, otherwise it holds this art layer, MaskedArt and its departed page.
            if (_retirement is { } batch)
            {
                batch.Completed -= _retired;
                batch.Dispose();
                _retirement = null;
                _retired = null;
            }
            Visual.StopAnimation(nameof(Windows.UI.Composition.Visual.Opacity));
            Visual.Brush = null;
            _brush.Source = null;
            _brush.Mask = null;
            _image.Surface = null;
            Visual.Dispose();
            _brush.Dispose();
            _image.Dispose();
            DisposeSurface(_surface);
        }
    }
}
