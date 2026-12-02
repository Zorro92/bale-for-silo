namespace Bale.Core.Detail;

/// <summary>A landing card's open may keep the visible artwork even when Detail resolves the route to its parent series.</summary>
public static class HeroLayerHandoff
{
    public static bool CanReuse(string? visibleContentId, string routeContentId, bool fromVisibleLanding) =>
        fromVisibleLanding && !string.IsNullOrEmpty(visibleContentId)
        && string.Equals(visibleContentId, routeContentId, StringComparison.Ordinal);
}
