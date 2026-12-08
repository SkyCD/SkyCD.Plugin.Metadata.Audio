using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Exceptions;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Sources;
using Xunit;

namespace SkyCD.Plugin.Metadata.Audio.Tests.AudioCD;

public sealed class MusicBrainzClientTests
{
    private const string MatchedBody = """
        {
          "disc": {
            "id": "49HHV7Eb8UKF3aQiNmu1GR8vKTY-",
            "releases": [
              {
                "id": "11111111-2222-3333-4444-555555555555",
                "title": "Test Album",
                "date": "1999-04-01",
                "country": "GB",
                "artist-credit": [{ "name": "Test Artist", "joinphrase": "" }],
                "label-info": [{ "label": { "name": "Test Label" } }],
                "media": [
                  {
                    "position": 1,
                    "tracks": [
                      {
                        "position": 1,
                        "title": "Opening",
                        "length": 202840,
                        "artist-credit": [{ "name": "Test Artist", "joinphrase": "" }]
                      }
                    ]
                  }
                ]
              }
            ]
          }
        }
        """;

    [Fact]
    public async Task MatchedDisc_ParsesReleaseAndTracks()
    {
        var handler = new StubHttpClient(_ => StubHttpClient.Json(MatchedBody));
        var client = CreateClient(handler);

        var disc = await client.LookupAsync("49HHV7Eb8UKF3aQiNmu1GR8vKTY-", CancellationToken.None);

        Assert.NotNull(disc);
        Assert.Equal("Test Album", disc.Album);
        Assert.Equal("Test Artist", disc.Artist);
        Assert.Equal("Test Artist", disc.AlbumArtist);
        Assert.Equal(1999, disc.Year);
        Assert.Equal("GB", disc.Country);
        Assert.Equal("Test Label", disc.Label);
        Assert.Equal("musicbrainz", disc.SourceKey);
        Assert.Equal("11111111-2222-3333-4444-555555555555", disc.MusicBrainzReleaseId);
        var track = Assert.Single(disc.Tracks);
        Assert.Equal(1, track.Number);
        Assert.Equal("Opening", track.Title);
        Assert.Equal("Test Artist", track.Artist);
        Assert.Equal(202.84, track.LengthSeconds);
    }

    [Fact]
    public async Task Request_CarriesUserAgentAndDiscIdQuery()
    {
        HttpRequestMessage? captured = null;
        var handler = new StubHttpClient(request =>
        {
            captured = request;
            return StubHttpClient.Json(MatchedBody);
        });

        await CreateClient(handler).LookupAsync("abcDEF123-", CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Contains("discid/abcDEF123-", captured.RequestUri!.AbsoluteUri);
        Assert.Contains("fmt=json", captured.RequestUri.Query);
        Assert.Contains(captured.Headers.GetValues("User-Agent"),
            value => value.Contains("SkyCD", StringComparison.Ordinal));
    }

    [Fact]
    public async Task MissingDisc_ReturnsNull()
    {
        var handler = new StubHttpClient(_ =>
            StubHttpClient.Json("{\"error\":\"Not Found\"}", HttpStatusCode.NotFound));

        Assert.Null(await CreateClient(handler).LookupAsync("unknown", CancellationToken.None));
    }

    [Fact]
    public async Task MalformedJson_IsReportedAsASourceException()
    {
        var handler = new StubHttpClient(_ => StubHttpClient.Json("{not json"));

        await Assert.ThrowsAsync<AudioCdSourceException>(() =>
            CreateClient(handler).LookupAsync("broken", CancellationToken.None));
    }

    [Fact]
    public async Task SlowSource_TimesOutInsteadOfHanging()
    {
        var handler = new StubHttpClient(async (_, token) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), token);
            return StubHttpClient.Json(MatchedBody);
        });
        var client = new MusicBrainzClient(handler,
            TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.LookupAsync("slow", CancellationToken.None));
    }

    [Fact]
    public async Task CallerCancellation_IsPropagated()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var handler = new StubHttpClient((_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult(StubHttpClient.Json(MatchedBody));
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateClient(handler).LookupAsync("cancelled", cancelled.Token));
    }

    [Fact]
    public async Task Lookup_RequestsHostPacing()
    {
        var handler = new StubHttpClient(_ => StubHttpClient.Json(MatchedBody));

        await CreateClient(handler).LookupAsync("disc", CancellationToken.None);

        Assert.Equal(TimeSpan.FromSeconds(1), handler.MinimumRequestInterval);
    }

    private static MusicBrainzClient CreateClient(StubHttpClient handler) =>
        new(handler, TimeSpan.FromSeconds(5));
}
