using System.Runtime.CompilerServices;
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.Graphics.Display;
using Windows.UI.Core;
using Windows.UI.Xaml.Controls;

namespace Bale.Xbox;

public sealed partial class BrowsePage
{
    private readonly ConditionalWeakTable<ScrollViewer, object> _artworkScrollers = new();
    private bool _homeArtworkQueued;
#if DEBUG_SERVER
    private readonly HashSet<CardView> _homeArtworkWindow = new();
#endif

    private void QueueHomeArtwork()
    {
        if (!IsHome || !CanFocusHome || _homeArtworkQueued || UiResidency.IsSuppressed) return;
        _homeArtworkQueued = true;
        _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, LoadHomeArtwork);
    }

    private void LoadHomeArtwork()
    {
        _homeArtworkQueued = false;
        if (!CanFocusHome || UiResidency.IsSuppressed || RowsScroller.ViewportHeight <= 0) return;
        try
        {
#if DEBUG_SERVER
            _homeArtworkWindow.Clear();
#endif
            var scale = RowsScroller.XamlRoot?.RasterizationScale ?? DisplayInformation.GetForCurrentView().RawPixelsPerViewPixel;
            var top = RowsScroller.VerticalOffset;
            var bottom = top + RowsScroller.ViewportHeight;
            var heading = LayoutV2.Enabled ? LayoutV2.Tokens.HeadingRailTop : HomeRowVirtualization.EstimateRailTop;
            for (var index = 0; index < _rows.Count; index++)
            {
                var row = _rows[index];
                if (!row.IsRealized || row.SlotLayout is not { } layout || RowTop(index) is not { } rowTop) continue;
                var artTop = rowTop + heading;
                if (artTop >= bottom || artTop + row.CardHeight <= top) continue;
                if (TreeRailList(index) is not { } list || FindChild<ScrollViewer>(list) is not { } scroller) continue;
                if (!_artworkScrollers.TryGetValue(scroller, out _))
                {
                    _artworkScrollers.Add(scroller, new());
                    scroller.ViewChanged += (_, _) => QueueHomeArtwork();
                }
                var window = ArtworkWindow.ForRail(layout, row.Cards.Count, scroller.HorizontalOffset, scroller.ViewportWidth);
                for (var slot = window.Start; slot < window.End; slot++)
                {
                    if (row.Cards[slot] is not CardView card) continue;
#if DEBUG_SERVER
                    _homeArtworkWindow.Add(card);
#endif
                    card.EnsureArtwork(scale);
                    if (card.Image is { } image) Artwork.Track(image)?.Restore();
                }
            }
        }
        catch (Exception ex) { Log.Error("Home artwork viewport", ex); }
    }
}
