using Bale.Core.Detail;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Bale.Xbox.Controls;

/// <summary>A read-only technical strip. Landing shows badges and Detail shows the selected tracks.</summary>
public sealed partial class VideoDetailsStrip : UserControl
{
    public VideoDetailsStrip() => InitializeComponent();

    internal void UsePlaybackSummary()
    {
        Badges.Visibility = Visibility.Collapsed;
        PlaybackSummary.Visibility = Visibility.Visible;
    }

    internal void ShowPlayback(PlaybackSummaryValues values)
    {
        UsePlaybackSummary();
        ShowPlaybackValue(PlaybackVersionSlot, PlaybackVersion, PlaybackVersionSkeleton, values.Version);
        ShowPlaybackValue(PlaybackAudioSlot, PlaybackAudio, PlaybackAudioSkeleton, values.Audio);
        ShowPlaybackValue(PlaybackSubtitleSlot, PlaybackSubtitle, PlaybackSubtitleSkeleton, values.Subtitles);
    }

    internal void ShowBadges(IReadOnlyList<string> badges)
    {
        PlaybackSummary.Visibility = Visibility.Collapsed;
        Badges.Children.Clear();
        foreach (var badge in badges)
        {
            Badges.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x3D, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(0.5),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(6, 2.5, 6, 2.5),
                Child = new TextBlock
                {
                    Text = badge,
                    FontSize = 9,
                    FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                    CharacterSpacing = 60,
                    Foreground = new SolidColorBrush(Color.FromArgb(0xEB, 0xFF, 0xFF, 0xFF)),
                },
            });
        }

        Badges.Visibility = badges.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (double.IsNaN(Height)) Visibility = Badges.Visibility;
    }

    private static void ShowPlaybackValue(Grid slot, TextBlock value, Border skeleton, string? text)
    {
        value.Text = text ?? string.Empty;
        value.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
        skeleton.Visibility = text is null ? Visibility.Visible : Visibility.Collapsed;
        FitPlaybackValue(slot, value);
    }

    private void OnPlaybackValueSizeChanged(object sender, SizeChangedEventArgs e)
    {
        FitPlaybackValue(PlaybackVersionSlot, PlaybackVersion);
        FitPlaybackValue(PlaybackAudioSlot, PlaybackAudio);
        FitPlaybackValue(PlaybackSubtitleSlot, PlaybackSubtitle);
    }

    /// <summary>TvPlaybackSummaryItem shrinks only the value's font to 0.75 before ellipsizing; line height stays fixed.</summary>
    private static void FitPlaybackValue(Grid slot, TextBlock value)
    {
        if (slot is null || value is null || slot.ActualWidth <= 0 || value.Visibility != Visibility.Visible) return;
        // Reset to the XAML style's size without reading a resource dictionary under Native AOT.
        value.ClearValue(TextBlock.FontSizeProperty);
        var fontSize = value.FontSize;
        var measure = new TextBlock
        {
            Text = value.Text,
            FontFamily = value.FontFamily,
            FontSize = fontSize,
            FontWeight = value.FontWeight,
            CharacterSpacing = value.CharacterSpacing,
        };
        measure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        value.FontSize = fontSize * Math.Clamp(slot.ActualWidth / Math.Max(1, measure.DesiredSize.Width), 0.75, 1);
    }

}
