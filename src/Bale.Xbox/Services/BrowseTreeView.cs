using Bale.Core.Browse;

namespace Bale.Xbox.Services;

/// <summary>
/// Where Browse's rails stood when it was left: the remembered card, each row's last-focused card (row id → card key,
/// <see cref="BrowseFocus.CardKey"/>), each rail's horizontal offset, the page's vertical offset and the marquee's card.
/// Data only, so neither the old page, its models nor its bitmaps outlive it through this.
/// </summary>
internal sealed record BrowseTreeView(
    BrowseReturnTarget? Focus,
    IReadOnlyDictionary<string, string> RowFocus,
    IReadOnlyDictionary<string, double> RowOffsets,
    double VerticalOffset,
    string? MarqueeKey);

/// <summary>Detail playback-return offsets, alongside its existing data-only season/episode/focus journal entry.</summary>
internal sealed record DetailTreeView(double VerticalOffset, IReadOnlyDictionary<string, double> RailOffsets);
