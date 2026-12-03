#if DEBUG_SERVER
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Shapes;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    private Canvas? _bottomHint;
    private string _hintMode = "off";
    private MediaRow? _hintRow;
    private readonly List<BitmapImage> _hintImages = new();

    internal void RefreshBottomHint()
    {
        var mode = IsHome && _isLoaded ? DebugLayoutPreview.BottomHint : "off";
        var next = (_lastCard?.Row ?? 0) + 1;
        var row = mode == "ghost" && next < _rows.Count ? _rows[next].Row : null;
        if (mode == _hintMode && ReferenceEquals(row, _hintRow)) return;
        ClearBottomHint();
        _hintMode = mode;
        _hintRow = row;
        if (mode == "off") return;

        var tokens = LayoutV2.Tokens;
        const double ghostTop = 521;
        _bottomHint = new Canvas { IsHitTestVisible = false };
        BrowseRoot.Children.Add(_bottomHint);
        if (mode == "glow")
        {
            var fill = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            fill.GradientStops.Add(new GradientStop { Offset = 0, Color = Color.FromArgb(0, 255, 255, 255) });
            fill.GradientStops.Add(new GradientStop { Offset = 1, Color = Color.FromArgb(26, 255, 255, 255) });
            var glow = new Rectangle { Width = tokens.Platform.Width, Height = tokens.Platform.Height - tokens.SafeBottom, Fill = fill };
            Canvas.SetTop(glow, tokens.SafeBottom);
            _bottomHint.Children.Add(glow);
            return;
        }

        if (row is null || row.Shape != CardShape.Poster) return;
        const int bands = 8;
        var slots = tokens.Poster;
        var height = tokens.Platform.Height - ghostTop;
        var bandHeight = height / bands;
        var index = 0;
        foreach (var card in row.Cards.DistinctBy(card => BrowseFocus.CardKey(row, card)).Take(slots.Count))
        {
            var left = slots.LeftPositions[index++];
            if (card.ImageUrl is not { } uri || !Artwork.HasDiskCopy(uri)) continue;
            var art = Artwork.Load(uri, width: (int)Math.Ceiling(slots.Width), kind: "poster");
            _hintImages.Add(art);
            // Direct XAML images share one decoded bitmap; clipped bands fade over the transparent page.
            for (var band = 0; band < bands; band++)
            {
                var slice = new Image
                {
                    Source = art, Width = slots.Width, Height = slots.Height, Stretch = Stretch.UniformToFill,
                    Opacity = 0.55 * (band + 0.5) / bands,
                    Clip = new RectangleGeometry { Rect = new Rect(0, band * bandHeight, slots.Width, bandHeight) },
                };
                Canvas.SetLeft(slice, left);
                Canvas.SetTop(slice, ghostTop);
                _bottomHint.Children.Add(slice);
            }
        }
    }

    private void ClearBottomHint()
    {
        if (_bottomHint is { } hint) BrowseRoot.Children.Remove(hint);
        _bottomHint = null;
        foreach (var image in _hintImages) Artwork.Track(image)?.Release();
        _hintImages.Clear();
        _hintRow = null;
        _hintMode = "off";
    }
}
#endif
