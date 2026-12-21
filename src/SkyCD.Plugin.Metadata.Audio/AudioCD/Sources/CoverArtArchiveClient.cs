using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Networking;

namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Sources;

/// <summary>
/// Cover Art Archive front image lookup. The requested size selects the largest thumbnail that still covers
/// it, and a missing image returns null so that a disc without artwork still imports.
/// </summary>
public sealed class CoverArtArchiveClient : ICoverArtLookup
{
    public const string BaseUrl = "https://coverartarchive.org/release/";

    private readonly IHttpClientService http;
    private readonly TimeSpan requestTimeout;

    public CoverArtArchiveClient(IHttpClientService http, TimeSpan requestTimeout)
    {
        this.http = http;
        this.requestTimeout = requestTimeout;
    }

    public Task<CoverArtImage?> FetchAsync(string releaseId, int size, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(releaseId))
        {
            return Task.FromResult<CoverArtImage?>(null);
        }

        var url = $"{BaseUrl}{Uri.EscapeDataString(releaseId)}/{SelectVariant(size)}";
        return AudioCdHttp.GetAsync(http, url, requestTimeout, cancellationToken, ReadImageAsync);
    }

    private static async Task<CoverArtImage?> ReadImageAsync(HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var data = await AudioCdHttp.ReadBoundedBytesAsync(response, cancellationToken).ConfigureAwait(false);
        if (data is null || data.Length == 0)
        {
            return null;
        }

        var contentType = response.Content.Headers.ContentType?.MediaType;
        return new CoverArtImage(data, string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType);
    }

    /// <summary>Maps a target size to the smallest documented thumbnail that is at least that large.</summary>
    internal static string SelectVariant(int size) => size switch
    {
        <= 250 => "front-250",
        <= 500 => "front-500",
        _ => "front-1200"
    };
}
