using Bale.Core;
using Bale.Core.Browse;

namespace Bale.Xbox.Services;

/// <summary>
/// After playback, Home's rows are read once in the background while Detail is still showing, so Back shows the new
/// Continue Watching order at once and focus lands on the title in its new place. A deliberate deviation: the official
/// clients only re-read Home after it is visible again (TvHomeScreen.kt, HomeView.swift, HomeScreen.bs) and reshuffle
/// the rows a moment after Back. A read that is not finished, too old, or for another session or profile is dropped,
/// and Home refreshes as before.
/// </summary>
internal static class HomePrefetch
{
    /// <summary>Older rows are not used: the ordinary return refresh is fresher than a read the user walked away from.</summary>
    internal static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(60);

    private sealed record Entry(SiloClient Client, string ProfileId, long StartedAt, Task<IReadOnlyList<MediaRow>?> Rows);

    private static Entry? _entry;

    /// <summary>Starts the read once the player's final position has reached the server.</summary>
    internal static void Start(SiloClient? client)
    {
        if (client is not { ProfileId: { Length: > 0 } profileId }) return;
        Volatile.Write(ref _entry, new Entry(client, profileId, Environment.TickCount64, ReadAsync(client)));
    }

    /// <summary>The finished read for this session and profile, at most once; null leaves Home to its own refresh.</summary>
    internal static IReadOnlyList<MediaRow>? TakeReady(SiloClient client, string? profileId)
    {
        var entry = Interlocked.Exchange(ref _entry, null);
        if (entry is null || !ReferenceEquals(entry.Client, client) || entry.ProfileId != profileId) return null;
        if (Environment.TickCount64 - entry.StartedAt > (long)MaxAge.TotalMilliseconds) return null;
        return entry.Rows.IsCompletedSuccessfully ? entry.Rows.Result : null;
    }

    private static async Task<IReadOnlyList<MediaRow>?> ReadAsync(SiloClient client)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            return await client.Browse.LoadHomeAsync(LayoutV2.LandingArtwork, timeout.Token).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            // Home's own return refresh covers a failed read.
            Log.Info($"Home: prefetch after playback failed ({error.GetType().Name})");
            return null;
        }
    }
}
