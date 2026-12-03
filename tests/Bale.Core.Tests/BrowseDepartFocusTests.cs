using Bale.Core.Browse;
using Bale.Xbox.Services;
using Bale.Xbox.Views;

namespace Bale.Core.Tests;

/// <summary>
/// Home's Back target is fixed when the page starts leaving (BrowseTreeRestore.Snapshot): focus that moves while the page
/// goes must not change the card and row a rebuilt Home returns to.
/// </summary>
public class BrowseDepartFocusTests
{
    [Fact]
    public void BackReturnsToTheCardFocusedWhenThePageLeftEvenIfFocusMovedWhileItWent()
    {
        var rows = Rows();
        var opened = rows[0].Cards[1];
        rows[0].LastFocused = opened;
        var departed = BrowseTreeRestore.Snapshot(rows, (0, opened));

        // While the page goes, focus drifts to the next row's first card.
        rows[1].LastFocused = rows[1].Cards[0];
        rows[0].LastFocused = rows[0].Cards[0];

        var rebuilt = Rows();
        var restored = BrowseTreeRestore.Restore(rebuilt, View(departed));
        Assert.NotNull(restored);
        Assert.Equal(0, restored.Value.Row);
        Assert.Same(rebuilt[0].Cards[1], restored.Value.Card);
        Assert.Same(rebuilt[0].Cards[1], rebuilt[0].LastFocused);
    }

    [Fact]
    public void SnapshotRemembersEveryRowsCardAndTheFocusedCardWins()
    {
        var rows = Rows();
        rows[0].LastFocused = rows[0].Cards[0];
        rows[1].LastFocused = rows[1].Cards[2];
        var snapshot = BrowseTreeRestore.Snapshot(rows, (0, rows[0].Cards[2]));

        Assert.Equal(new BrowseReturnTarget("a", "a2", 0, 2), snapshot.Focus);
        Assert.Equal("a2", snapshot.RowFocus["a"]);
        Assert.Equal("b2", snapshot.RowFocus["b"]);

        var rebuilt = Rows();
        BrowseTreeRestore.Restore(rebuilt, View(snapshot));
        Assert.Same(rebuilt[1].Cards[2], rebuilt[1].LastFocused);
    }

    [Fact]
    public void NoFocusedCardLeavesNoTarget()
    {
        var snapshot = BrowseTreeRestore.Snapshot(Rows(), null);
        Assert.Null(snapshot.Focus);
        Assert.Empty(snapshot.RowFocus);
    }

    private static BrowseTreeView View(BrowseFocusSnapshot snapshot) =>
        new(snapshot.Focus, snapshot.RowFocus, new Dictionary<string, double>(), 0, null);

    private static List<RowView> Rows() => [Row("a"), Row("b")];

    private static RowView Row(string id) => new(new MediaRow(id, "", "recently_added", false, CardShape.Poster,
        [Card(id + "0"), Card(id + "1"), Card(id + "2")]));

    private static MediaCard Card(string id) => new(
        id, "movie", "", null, null, null, null, null, null, null, null, null, null, [], null, null, null);
}
