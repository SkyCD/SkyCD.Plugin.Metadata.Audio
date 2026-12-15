using SkyCD.SDK.Services;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Properties;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Audio.Models;
using SkyCD.Plugin.Metadata.Audio.Parsing;

namespace SkyCD.Plugin.Metadata.Audio;

/// <summary>
/// Extracts normalized audio tags and technical stream facts. No playback or decoding of audio samples is
/// involved — only container and tag structures are read — and the source is never modified.
/// </summary>
/// <remarks>
/// A field the source does not carry is omitted rather than published as an empty string or zero, which is
/// what keeps "unknown" distinguishable from "none" in the catalog and in search.
/// </remarks>
public sealed class AudioMetadataPlugin : IMetadataGatherer
{
    public string SourceId => AudioSchema.MetadataSchemaId;
    public string DisplayName => "Audio Metadata";
    public bool IsSupported(MetadataGatheringInput input) =>
        input.MatchesFile(SupportedExtensions, SupportedContentTypes);

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private readonly AudioPluginOptions options;

    public AudioMetadataPlugin(ITranslationService registry, AudioPluginOptions? options = null)
    {
        this.options = options ?? AudioPluginOptions.Default;
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(AudioMetadataPlugin).Assembly,
            "SkyCD.Plugin.Metadata.Audio.Translations."));
    }

    public IReadOnlyList<string> SupportedExtensions => AudioSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => AudioSchema.ContentTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (input.FileName is null)
            return MetadataGatheringResult.Skip(SourceId);

        cancellationToken.ThrowIfCancellationRequested();
        if (!input.Stream.CanSeek)
            return MetadataGatheringResult.Skip(SourceId);

        var probe = await AudioProber.ProbeAsync(input, properties, options, cancellationToken).ConfigureAwait(false);
        input.Progress?.Report(new MediaProgress(0.8));

        properties[KnownPropertyKeys.Container] = probe.Container;
        properties[KnownPropertyKeys.HasCoverArt] = probe.CoverArt is not null;
        properties[KnownPropertyKeys.TagSource] = probe.Tags.Source ?? "none";

        AddText(properties, KnownPropertyKeys.AudioCodec, probe.Codec);
        AddText(properties, KnownPropertyKeys.Title, probe.Tags.Title);
        AddText(properties, KnownPropertyKeys.Artist, probe.Tags.Artist);
        AddText(properties, KnownPropertyKeys.Album, probe.Tags.Album);
        AddText(properties, KnownPropertyKeys.AlbumArtist, probe.Tags.AlbumArtist);
        AddText(properties, KnownPropertyKeys.Genre, probe.Tags.Genre);
        AddText(properties, AudioSchema.MusicBrainzRecordingId, probe.Tags.MusicBrainzRecordingId?.ToString("D"));
        AddInteger(properties, KnownPropertyKeys.TrackNumber, probe.Tags.TrackNumber);
        AddInteger(properties, KnownPropertyKeys.TrackCount, probe.Tags.TrackCount);
        AddInteger(properties, KnownPropertyKeys.DiscNumber, probe.Tags.DiscNumber);
        AddInteger(properties, KnownPropertyKeys.DiscCount, probe.Tags.DiscCount);
        AddInteger(properties, KnownPropertyKeys.Year, probe.Tags.Year);
        AddInteger(properties, KnownPropertyKeys.Bitrate, probe.BitrateBps);
        AddInteger(properties, KnownPropertyKeys.SampleRate, probe.SampleRateHz);
        AddInteger(properties, KnownPropertyKeys.Channels, probe.Channels);
        AddInteger(properties, KnownPropertyKeys.BitDepth, probe.BitDepth);

        if (probe.DurationSeconds is > 0)
        {
            // Rounded to milliseconds: enough to be exact for display and sorting, stable as a cache value.
            properties[KnownPropertyKeys.Duration] = Math.Round(probe.DurationSeconds.Value, 3);
        }

        input.Progress?.Report(new MediaProgress(1));
        return MetadataGatheringResult.Success(SourceId);
    }

    private static void AddText(IDictionary<string, object> properties, string key, string? text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            properties[key] = text;
        }
    }

    private static void AddInteger(IDictionary<string, object> properties, string key, long? number)
    {
        if (number is > 0)
        {
            properties[key] = number.Value;
        }
    }
}
