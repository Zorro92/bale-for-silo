using System.Collections.ObjectModel;
using System.ComponentModel;
using Bale.Core.Requests;
using Bale.Xbox.Services;
using Windows.UI.Xaml.Media.Imaging;

namespace Bale.Xbox.Views;

// XAML collection objects are partial for the Native AOT collection projections.
public sealed partial class RequestCardView(RequestTitle item, int width = RequestCardView.HubWidth) : INotifyPropertyChanged
{
    public const int HubWidth = 88;
    // RequestCardRail.swift:9: 220 points on the recommendations rail.
    public const int RecommendationWidth = 110;

    public double Width => width;
    public double Height => width * 3 / 2;
    public RequestTitle Item { get; private set; } = item;
    public BitmapImage? Image { get; private set; } = item.PosterUrl is { } poster ? Artwork.Load(poster, width, width * 3 / 2) : null;
    public event PropertyChangedEventHandler? PropertyChanged;

    public void Update(RequestTitle item)
    {
        if (Item.PosterUrl != item.PosterUrl)
        {
            Image = item.PosterUrl is { } poster ? Artwork.Load(poster, width, width * 3 / 2) : null;
        }
        Item = item;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

/// <summary>TvRequestsPage.kt: row-unique keys and surviving instances keep per-row focus across refreshes.</summary>
public sealed partial class RequestRowView(RequestRow row) : INotifyPropertyChanged
{
    public string Key { get; } = row.Key;
    public string Title { get; private set; } = row.Title;
    public string? Eyebrow { get; private set; } = row.Eyebrow;
    public ObservableCollection<RequestCardView> Cards { get; } = new(row.Items.Select(item => new RequestCardView(item)));
    public RequestCardView? LastFocused { get; set; }
    internal Rail? Rail { get; set; }
    public event PropertyChangedEventHandler? PropertyChanged;

    public void Update(RequestRow row)
    {
        var rememberedIndex = LastFocused is { } last ? Cards.IndexOf(last) : -1;
        Title = row.Title;
        Eyebrow = row.Eyebrow;
        var index = 0;
        foreach (var item in row.Items)
        {
            var existing = Cards.Skip(index).FirstOrDefault(card => card.Item.Key == item.Key);
            if (existing is null) Cards.Insert(index, new RequestCardView(item));
            else
            {
                var previous = Cards.IndexOf(existing);
                if (previous != index) Cards.Move(previous, index);
                existing.Update(item);
            }
            index++;
        }
        while (Cards.Count > index) Cards.RemoveAt(Cards.Count - 1);
        // TvRequestsPage.kt: a focused card that left (removed or cancelled) hands focus to the card that took its place.
        if (LastFocused is not null && !Cards.Contains(LastFocused))
            LastFocused = Cards.Count > 0 ? Cards[Math.Clamp(rememberedIndex, 0, Cards.Count - 1)] : null;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}

// The Frame journal retains this per-entry snapshot; recommendations push distinct instances.
public sealed record RequestDetailEntry(string MediaType, long TmdbId)
{
    public string FocusArea { get; set; } = "primary";
    public string? RecommendationKey { get; set; }
    public double ScrollOffset { get; set; }
    public double RailOffset { get; set; }
}
