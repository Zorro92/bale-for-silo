using System.Net;
using System.Text.Json;
using Bale.Core.Browse;
using Bale.Core.Connection;

namespace Bale.Core;

public sealed partial class SiloClient
{
    /// <summary>Reads the acting profile's overlay choices and this server's defaults. This client never writes either.</summary>
    public async Task<CardOverlayPreferences> ReadCardOverlaysAsync(CancellationToken cancellation = default)
    {
        var scope = ProfileId is { } profile ? CaptureProfileScope(profile) : null;
        var config = ReadOverlayJsonAsync("settings/overlay-config", scope, cancellation);
        var effective = scope is null ? Task.FromResult(default(JsonElement))
            : ReadOverlayJsonAsync("settings/values/effective?keys=ui.card_overlays&keys=ui.card_overlays_enabled", scope, cancellation);

        await Task.WhenAll(config, effective).ConfigureAwait(false);
        scope?.CheckCurrent();
        return CardOverlayPreferences.FromResponses(effective.Result, config.Result);
    }

    private async Task<JsonElement> ReadOverlayJsonAsync(string route, ProfileRequestOption? scope, CancellationToken cancellation)
    {
        // Read the unconstrained settings document as JSON, including fields a newer server may send.
        using var request = new HttpRequestMessage(HttpMethod.Get, ServerAddress.ToBaseUrl(Server) + "/api/v2/" + route);
        request.Headers.Accept.ParseAdd("application/json");
        if (scope is not null)
            request.Options.Set(new HttpRequestOptionsKey<ProfileRequestOption>(typeof(ProfileRequestOption).FullName!), scope);

        using var reply = await _connection.Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        if (reply.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NotImplemented) return default;
        reply.EnsureSuccessStatusCode();
        using var stream = await reply.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        using var result = await JsonDocument.ParseAsync(stream, cancellationToken: cancellation).ConfigureAwait(false);
        return result.RootElement.Clone();
    }
}
