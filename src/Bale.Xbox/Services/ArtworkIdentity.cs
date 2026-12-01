using System.Security.Cryptography;
using System.Text;

namespace Bale.Xbox.Services;

/// <summary>
/// Which image an artwork URL names: the identity the disk cache has always keyed files by, now also used to decide
/// whether a bound bitmap, the marquee backdrop or a sampled tint needs replacing after a refresh. Silo signs artwork
/// URLs with a query that rotates (silo-server internal/artworkurl/artworkurl.go, internal/s3client/client.go: a new
/// value every issuance window, and on every read for art without a revision in its key served from S3/Cloudflare)
/// while each image revision has its own path, so a re-signed URL for the same path is the same image. An image
/// replaced in place under the same path was already served from the disk cache by this identity, so comparing by it
/// shows nothing older than before.
/// </summary>
internal static class ArtworkIdentity
{
    /// <summary>
    /// Host and path. DiceBear avatars are generated from the query (?seed=), so it stays in theirs, or every preset
    /// of a style would share one image (ThumbhashImage.kt keys by URL by default).
    /// </summary>
    internal static string Of(Uri uri)
    {
        // Artwork URLs are absolute (BrowseFeed.Resolve); anything else compares as written instead of throwing.
        if (!uri.IsAbsoluteUri) return uri.OriginalString;
        var identity = uri.Host + uri.AbsolutePath;
        if (uri.Host.EndsWith("dicebear.com", StringComparison.OrdinalIgnoreCase)) identity += uri.Query;
        return identity;
    }

    internal static bool SameSource(Uri? first, Uri? second) => Equals(first, second)
        || first is not null && second is not null && Of(first) == Of(second);

    /// <summary>The disk cache's file name. Keep the extension, so a cached file can be identified by eye.</summary>
    internal static string CacheKey(Uri uri)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Of(uri)));
        var extension = Path.GetExtension(uri.AbsolutePath);
        return Convert.ToHexString(hash, 0, 16) + (extension.Length is > 1 and <= 5 ? extension.ToLowerInvariant() : ".img");
    }
}
