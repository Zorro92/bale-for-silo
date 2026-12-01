using System.Collections.Specialized;
using System.Globalization;
using System.Text.RegularExpressions;
using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;

namespace Bale.Core.Tests;

/// <summary>
/// RowView/CardView reconciliation on a quiet refresh (the real BrowseViews.cs with BrowseViewStubs): which models,
/// bitmaps and notifications survive. Tests here change process-wide debug switches, so they restore them in finally.
/// </summary>
public class BrowseViewReentryTests
{
    [Fact]
    public void SignedArtRefreshKeepsCardsBitmapsAndReturnFocusButPublishesNewProgress()
    {
        var card = Card("one", "revision", 1);
        var row = new RowView(new MediaRow("row", "", "recently_added", false, CardShape.Poster, [card]));
        var view = Assert.IsType<CardView>(row.Cards[0]);
        row.LastFocused = view;
        var image = view.Image;
        var events = new List<NotifyCollectionChangedAction>();
        row.Cards.CollectionChanged += (_, args) => events.Add(args.Action);
        var changes = 0;
        view.PropertyChanged += (_, _) => changes++;
        var next = card with { ImageUrl = Art("revision", 2), Progress = .5 };
        var (resigned, replaced) = (Counter("card-art-resigned"), Counter("card-art-new"));
        row.Update(row.Row with { Cards = [next] });
        Assert.Equal((resigned + 1, replaced), (Counter("card-art-resigned"), Counter("card-art-new")));
        Assert.Same(view, row.Cards[0]);
        Assert.Same(view, row.LastFocused);
        Assert.Same(image, view.Image);
        // The kept bitmap restores from the newest signature later.
        Assert.Equal(next.ImageUrl, image!.Recipe);
        Assert.Equal(50, view.ProgressPercent);
        Assert.Empty(events);
        Assert.True(changes > 0);
        // A real revision and a drawn-size change each require a new decode.
        view.Update(next with { ImageUrl = Art("new-revision", 2) }, "", 88, 132, false);
        Assert.NotSame(image, view.Image);
        Assert.Equal(Art("new-revision", 2), view.Image!.Recipe);
        Assert.Equal((resigned + 1, replaced + 1), (Counter("card-art-resigned"), Counter("card-art-new")));
        image = view.Image;
        view.Update(view.Card, "", 180, 101, true);
        Assert.NotSame(image, view.Image);
        Assert.Equal(180, view.Image!.Width);
        // Art that goes away is dropped; art that comes back is loaded again.
        view.Update(view.Card with { ImageUrl = null }, "", 180, 101, true);
        Assert.Null(view.Image);
        view.Update(view.Card with { ImageUrl = Art("new-revision", 3) }, "", 180, 101, true);
        Assert.Equal(Art("new-revision", 3), view.Image!.Recipe);
    }

    [Fact]
    public void QuietRefreshMovesSurvivingCardsWithoutLosingTheirFocusOrDecodedArt()
    {
        var one = Card("one", "one", 1);
        var two = Card("two", "two", 1);
        var row = new RowView(new MediaRow("row", "", "recently_added", false, CardShape.Poster, [one, two]));
        var view = Assert.IsType<CardView>(row.Cards[1]);
        var image = view.Image;
        row.LastFocused = view;
        row.Update(row.Row with { Cards = [two with { ImageUrl = Art("two", 2) }, one] });
        Assert.Same(view, row.Cards[0]);
        Assert.Same(image, view.Image);
        Assert.Same(view, row.LastFocused);
    }

    [Fact]
    public void ArtReuseOffBringsBackTheSignedUrlComparisonForTheConsoleAb()
    {
        var card = Card("one", "revision", 1);
        var view = new CardView(card, "", 88, 132, false);
        var image = view.Image;
        var (resigned, replaced) = (Counter("card-art-resigned"), Counter("card-art-new"));
        Assert.True(DebugReentry.Switches.TryApply(new Dictionary<string, string> { ["art-reuse"] = "off" }));
        try
        {
            view.Update(card with { ImageUrl = Art("revision", 2) }, "", 88, 132, false);
            Assert.NotSame(image, view.Image);
            // Still counted as a re-signed URL, so A and B show the same churn and differ only in replaced bitmaps.
            Assert.Equal((resigned + 1, replaced + 1), (Counter("card-art-resigned"), Counter("card-art-new")));
            // The same signed URL is still the same image.
            image = view.Image;
            view.Update(view.Card, "", 88, 132, false);
            Assert.Same(image, view.Image);
        }
        finally
        {
            Assert.True(DebugReentry.Switches.TryApply(new Dictionary<string, string> { ["art-reuse"] = "on" }));
        }
        Assert.True(DebugReentry.Switches.Enabled("art-reuse"));
    }

    [Fact]
    public void NotifyAblationUpdatesTheModelWithoutRebindingSurvivingCards()
    {
        var card = Card("one", "revision", 1);
        var row = new RowView(new MediaRow("row", "", "recently_added", false, CardShape.Poster, [card]));
        var view = Assert.IsType<CardView>(row.Cards[0]);
        var changes = 0;
        row.PropertyChanged += (_, _) => changes++;
        view.PropertyChanged += (_, _) => changes++;
        var notified = Counter("card-notify");
        DebugReentry.SilentBindings = true;
        try
        {
            row.Update(row.Row with { Cards = [card with { Progress = .75 }] });
        }
        finally
        {
            DebugReentry.SilentBindings = false;
        }
        Assert.Equal(75, view.ProgressPercent);
        Assert.Equal(0, changes);
        Assert.Equal(notified, Counter("card-notify"));
        // Without the ablation the same update notifies both again; only the bound card counts as notified.
        row.Update(row.Row with { Cards = [card with { Progress = .25 }] });
        Assert.Equal(2, changes);
        Assert.Equal(notified + 1, Counter("card-notify"));
    }

    private static int Counter(string name)
    {
        var match = Regex.Match(DebugUiMemory.State.DescribeActivity(), $"(?:^| ){Regex.Escape(name)}=([0-9]+)");
        Assert.True(match.Success, name);
        return int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    private static Uri Art(string revision, int expires) => new($"https://example.invalid/art/{revision}.png?expires={expires}");
    private static MediaCard Card(string id, string revision, int expires) => new(
        id, "movie", "", null, Art(revision, expires), null, null, null, null, null, null, null, null, [], null, null, null);
}
