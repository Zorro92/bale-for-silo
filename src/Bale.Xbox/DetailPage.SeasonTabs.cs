using Bale.Core.Detail;
using Bale.Xbox.Services;
using Bale.Xbox.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Input;

namespace Bale.Xbox;

public sealed partial class DetailPage
{
    private readonly SeasonTabDwell _seasonDwell = new();
    private readonly DispatcherTimer _seasonDwellTimer = new();

    private void OnSeasonFocus(object sender, RoutedEventArgs e)
    {
        StopSeasonDwell();
        if (!_active || sender is not FrameworkElement { DataContext: SeasonView view }
            || ReferenceEquals(view, _selectedTab)) return;
        var index = _tabs.IndexOf(view);
        if (index < 0) return;
        _seasonDwell.Begin(index, Environment.TickCount64);
        _seasonDwellTimer.Interval = TimeSpan.FromMilliseconds(SeasonTabDwell.Milliseconds);
        _seasonDwellTimer.Start();
    }

    private void OnSeasonBlur(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, FocusManager.GetFocusedElement())) return;
        StopSeasonDwell();
    }

    private void StopSeasonDwell()
    {
        _seasonDwellTimer.Stop();
        _seasonDwell.Cancel();
    }

    private async void OnSeasonDwell(object? sender, object e)
    {
        _seasonDwellTimer.Stop();
        if (!_active || FocusManager.GetFocusedElement() is not FrameworkElement { DataContext: SeasonView view })
        {
            _seasonDwell.Cancel();
            return;
        }
        var now = Environment.TickCount64;
        if (_seasonDwell.Take(_tabs.IndexOf(view), now) is not null)
            await PickSeasonAsync(view);
        else if (_seasonDwell.Remaining(now) is > 0 and var remaining)
        {
            _seasonDwellTimer.Interval = TimeSpan.FromMilliseconds(remaining);
            _seasonDwellTimer.Start();
        }
    }

    private async void OnSeasonClick(object sender, RoutedEventArgs e)
    {
        // A press remains an explicit selection and can retry an empty or failed season.
        StopSeasonDwell();
        UpdateTabs();
        if (sender is FrameworkElement { DataContext: SeasonView view }
            && (!ReferenceEquals(view, _selectedTab) || _episodeCount == 0))
            await PickSeasonAsync(view);
    }

    private async Task PickSeasonAsync(SeasonView view)
    {
        try
        {
            // TVSeriesDetailView.swift commits a settled tab and positions the same rail at its first episode.
            _seriesOverview = false;
            await SelectTabAsync(view, firstEpisode: true);
        }
        catch (Exception ex) { Log.Error("Season select", ex); }
    }
}
