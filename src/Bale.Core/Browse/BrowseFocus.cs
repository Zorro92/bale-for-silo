using Bale.Core.Native;

namespace Bale.Core.Browse;

public sealed record BrowseReturnTarget(string SectionId, string ItemId, int SectionIndex, int ItemIndex);
public readonly record struct BrowseReturnPosition(int SectionIndex, int ItemIndex);

/// <summary>TvSkylineSectionFeed.kt: resolve against rendered rows, by identity before index.</summary>
public static class BrowseFocus
{
    // TvMediaRow.kt includes Explore all as a focusable slot after the deduplicated media cards.
    public const string ExploreAllKey = "\0explore-all";

    /// <summary>
    /// A card's identity in its row (TvMediaRow.kt, Android 45a869871): a progress row keys an episode by its
    /// series, so when Continue Watching or Next Up moves a show on to its next episode the card updates in place
    /// and focus stays on the show; every other card is its content.
    /// </summary>
    public static string CardKey(MediaRow row, MediaCard card) =>
        CardMenu.IsProgressRow(row.SectionType) && card.Type.Trim().Equals("episode", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(card.SeriesId)
            ? "\0series:" + card.SeriesId
            : card.ContentId;

    /// <summary>Resolution itself lives in Rust (rail/focus.rs <c>resolve_return</c>); <see cref="CardKey"/> stays here.</summary>
    public static unsafe BrowseReturnPosition? Resolve(IReadOnlyList<MediaRow> rows, BrowseReturnTarget? target)
    {
        using var pins = new PinnedIds();
        var native = pins.Rows(rows);
        NativeReturnPosition position;
        byte found;
        if (target is null)
        {
            found = BaleCoreRail.bale_core_rail_browse_resolve(&native, null, &position);
        }
        else
        {
            var nativeTarget = new NativeReturnTarget
            {
                SectionId = pins.Text(target.SectionId),
                ItemId = pins.Text(target.ItemId),
                SectionIndex = target.SectionIndex,
                ItemIndex = target.ItemIndex,
            };
            found = BaleCoreRail.bale_core_rail_browse_resolve(&native, &nativeTarget, &position);
        }
        return found != 0 ? new(position.SectionIndex, position.ItemIndex) : null;
    }
}
