using Windows.UI.Xaml;

namespace Bale.Xbox.Themes;

/// <summary>Code-behind for the shared card DataTemplates so compiled x:Bind works under Native AOT.</summary>
public sealed partial class MediaCards : ResourceDictionary
{
    public MediaCards()
    {
        InitializeComponent();
    }
}
