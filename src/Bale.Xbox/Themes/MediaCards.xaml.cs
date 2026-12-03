using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;

namespace Bale.Xbox.Themes;

/// <summary>Code-behind for the shared card DataTemplates so compiled x:Bind works under Native AOT.</summary>
public sealed partial class MediaCards : ResourceDictionary
{
    public MediaCards()
    {
        InitializeComponent();
    }

    private void OnCalendarPosterSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is Image { Source: BitmapImage image } && e.NewSize.Width > 0)
        {
            // Take the decode width from the themed layout, never a second copy of its poster size.
            image.DecodePixelWidth = (int)Math.Ceiling(e.NewSize.Width);
        }
    }
}
