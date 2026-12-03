namespace Bale.Xbox.Services;

/// <summary>
/// Which view Home's and the library landings' slot rows use (ui-spec §6.7 rule 10, docs/rust-port.md "Rail model
/// (phase 2)"): the rail view on the Rust rail model (default) or the stock ListView path (Rail.cs), kept for an A/B on the
/// console until phase 3 deletes it. bale-debug.sh rail-view switches it, in memory only; a row keeps the view it was built
/// with, so the switch shows on rows built afterwards (leave Home and come back: Home rebuilds its tree on return).
/// </summary>
internal static class RailViewMode
{
    internal static bool UseModel { get; set; } = true;

    internal static string Describe() =>
        $"rail-view={(UseModel ? "model" : "list")} (memory only; rows built after the switch use it, e.g. after leaving Home and coming back)\n";
}
