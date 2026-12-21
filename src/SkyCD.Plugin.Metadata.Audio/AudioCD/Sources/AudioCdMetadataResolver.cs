using SkyCD.SDK.Database.Catalog.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using SkyCD.SDK.Scanning.Indexing;
using Microsoft.Extensions.Logging;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Sources;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Export;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Models;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Parsing;

namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Sources;

/// <summary>
/// Turns a table of contents into a disc capture: queries the enabled sources in order, applies the disc and
/// track tag/cover options, and returns null when the disc cannot be identified. Network failures of any kind
/// are absorbed so that an unreachable or slow source never fails a scan.
/// </summary>
public sealed class AudioCdMetadataResolver
{
    private readonly IMusicBrainzLookup musicBrainz;
    private readonly IGnuDbLookup gnuDb;
    private readonly ICoverArtLookup coverArt;
    private readonly AudioCdCoverRenderer coverRenderer;

    public AudioCdMetadataResolver(IMusicBrainzLookup musicBrainz, IGnuDbLookup gnuDb, ICoverArtLookup coverArt,
        AudioCdCoverRenderer coverRenderer)
    {
        this.musicBrainz = musicBrainz;
        this.gnuDb = gnuDb;
        this.coverArt = coverArt;
        this.coverRenderer = coverRenderer;
    }

    public async Task<IReadOnlyList<IndexWorkItem>?> ResolveAsync(DiscToc toc, AudioCdSettings settings,
        IDictionary<string, object> properties,
        CancellationToken cancellationToken, ILogger? logger = null)
    {
        if (settings.Offline || settings.Sources.Count == 0)
        {
            return null;
        }

        var musicBrainzDiscId = DiscIdCalculator.ComputeMusicBrainzDiscId(toc);
        var cddbDiscId = DiscIdCalculator.ComputeCddbDiscId(toc);

        var disc = await LookupAsync(musicBrainzDiscId, toc, cddbDiscId, settings, cancellationToken, logger)
            .ConfigureAwait(false);
        if (disc is null)
        {
            return null;
        }

        var (discCover, trackCover) = await ResolveCoversAsync(disc.MusicBrainzReleaseId, settings, cancellationToken, logger)
            .ConfigureAwait(false);
        var tracks = BuildTracks(disc, toc, settings, trackCover);

        WriteDiscProperties(properties, disc, toc, musicBrainzDiscId, cddbDiscId, settings);
        if (discCover is not null)
            properties[KnownPropertyKeys.CoverImage] = discCover;

        return tracks;
    }

    private async Task<DiscMetadata?> LookupAsync(string musicBrainzDiscId, DiscToc toc, string cddbDiscId,
        AudioCdSettings settings, CancellationToken cancellationToken, ILogger? logger = null)
    {
        foreach (var source in settings.Sources)
        {
            try
            {
                DiscMetadata? match = null;
                if (source == AudioCdSource.MusicBrainz)
                {
                    match = await musicBrainz.LookupAsync(musicBrainzDiscId, cancellationToken)
                        .ConfigureAwait(false);
                }
                else if (source == AudioCdSource.GnuDb)
                {
                    match = await gnuDb.LookupAsync(toc, cddbDiscId, cancellationToken).ConfigureAwait(false);
                }

                if (match is not null)
                {
                    return match;
                }
            }
            catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
            {
                if (logger?.IsEnabled(LogLevel.Debug) == true)
                {
                    logger.LogDebug("Audio CD lookup via {Source} failed ({ExceptionType}).", source, exception.GetType().Name);
                }
            }
        }

        return null;
    }

    private async Task<(byte[]? Disc, byte[]? Track)> ResolveCoversAsync(
        string? releaseId, AudioCdSettings settings, CancellationToken cancellationToken, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(releaseId) || (!settings.DiscCovers && !settings.TrackCovers))
        {
            return (null, null);
        }

        var largest = Math.Max(settings.DiscCovers ? settings.DiscCoverSize : 0,
            settings.TrackCovers ? settings.TrackCoverSize : 0);

        CoverArtImage? image;
        try
        {
            image = await coverArt.FetchAsync(releaseId, largest, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (IsRecoverable(exception, cancellationToken))
        {
            if (logger?.IsEnabled(LogLevel.Debug) == true)
            {
                logger.LogDebug("Audio CD cover lookup failed ({ExceptionType}).", exception.GetType().Name);
            }

            return (null, null);
        }

        if (image is null)
        {
            return (null, null);
        }

        var discCover = settings.DiscCovers
            ? coverRenderer.Render(image.Data, image.ContentType, settings.DiscCoverSize)
            : null;
        var trackCover = settings.TrackCovers
            ? coverRenderer.Render(image.Data, image.ContentType, settings.TrackCoverSize)
            : null;
        return (discCover, trackCover);
    }

    private static void WriteDiscProperties(IDictionary<string, object> values, DiscMetadata disc, DiscToc toc, string musicBrainzDiscId,
        string cddbDiscId, AudioCdSettings settings)
    {
        AddText(values, KnownPropertyKeys.Album, disc.Album);

        if (settings.DiscArtistTags)
        {
            AddText(values, KnownPropertyKeys.Artist, disc.Artist);
            AddText(values, KnownPropertyKeys.AlbumArtist, disc.AlbumArtist);
        }

        if (disc.Year is { } year)
        {
            values[KnownPropertyKeys.Year] = year;
        }

        AddText(values, KnownPropertyKeys.Genre, disc.Genre);
        AddText(values, AudioCdSchema.Country, disc.Country);
        AddText(values, AudioCdSchema.Label, disc.Label);
        values[KnownPropertyKeys.TrackCount] = toc.TrackCount;
        AddText(values, AudioCdSchema.MusicBrainzDiscId, musicBrainzDiscId);
        AddText(values, AudioCdSchema.CddbDiscId, cddbDiscId);
        AddText(values, AudioCdSchema.Source, disc.SourceKey);
    }

    private static IReadOnlyList<IndexWorkItem> BuildTracks(DiscMetadata disc, DiscToc toc,
        AudioCdSettings settings, byte[]? cover)
    {
        var tracks = new List<IndexWorkItem>(toc.TrackCount);

        for (var index = 0; index < toc.TrackCount; index++)
        {
            var number = toc.FirstTrack + index;
            var source = index < disc.Tracks.Count ? disc.Tracks[index] : null;

            var values = new Dictionary<string, object>();
            AddText(values, KnownPropertyKeys.Title, source?.Title);
            if (settings.TrackArtistTags)
            {
                AddText(values, KnownPropertyKeys.Artist, source?.Artist ?? disc.AlbumArtist);
            }

            AddText(values, KnownPropertyKeys.Album, disc.Album);
            values[KnownPropertyKeys.TrackNumber] = number;

            var endFrame = index + 1 < toc.TrackOffsetsFrames.Count
                ? toc.TrackOffsetsFrames[index + 1]
                : toc.LeadOutFrames;
            var lengthSeconds = Math.Round((endFrame - toc.TrackOffsetsFrames[index]) / 75d, 3);
            values[KnownPropertyKeys.Duration] = lengthSeconds;

            if (settings.TrackCovers && cover is not null)
                values[KnownPropertyKeys.CoverImage] = cover;

            tracks.Add(new IndexWorkItem(FormattableString.Invariant($"Track{number:00}.cda"), 0,
                static _ => Task.FromResult<Stream>(new MemoryStream()))
            {
                Properties = new PropertiesCollection(values.Select(pair => new KeyValuePair<string, object?>(pair.Key, pair.Value)))
            });
        }

        return tracks;
    }

    private static void AddText(IDictionary<string, object> values, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            values[key] = value;
        }
    }

    private static bool IsRecoverable(Exception exception, CancellationToken cancellationToken) =>
        exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested;
}
