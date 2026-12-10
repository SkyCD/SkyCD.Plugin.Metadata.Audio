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
    public string SourceId => Descriptor.Schema.Id;
    public string DisplayName => "Audio Metadata";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public MediaDescriptor FileDescriptor => Descriptor;

    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private readonly AudioPluginOptions options;

    public AudioMetadataPlugin()
        : this(AudioPluginOptions.Default)
    {
    }

    public AudioMetadataPlugin(AudioPluginOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public MediaDescriptor Descriptor =>
        new(AudioSchema.Extensions, AudioSchema.ContentTypes, AudioSchema.Metadata);

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (!IsSupported(target, input, properties))
            return MetadataGatheringResult.Skip(SourceId);

        cancellationToken.ThrowIfCancellationRequested();
        if (!input.Stream.CanSeek)
            return MetadataGatheringResult.Skip(SourceId);

        var probe = await AudioProber.ProbeAsync(input, properties, options, cancellationToken).ConfigureAwait(false);
        input.Progress?.Report(new MediaProgress(0.8));

        properties[AudioSchema.Container] = probe.Container;
        properties[AudioSchema.HasCoverArt] = probe.CoverArt is not null;
        properties[AudioSchema.TagSource] = probe.Tags.Source ?? "none";

        AddText(properties, AudioSchema.AudioCodec, probe.Codec);
        AddText(properties, AudioSchema.Title, probe.Tags.Title);
        AddText(properties, AudioSchema.Artist, probe.Tags.Artist);
        AddText(properties, AudioSchema.Album, probe.Tags.Album);
        AddText(properties, AudioSchema.AlbumArtist, probe.Tags.AlbumArtist);
        AddText(properties, AudioSchema.Genre, probe.Tags.Genre);
        AddText(properties, AudioSchema.MusicBrainzRecordingId, probe.Tags.MusicBrainzRecordingId?.ToString("D"));
        AddInteger(properties, AudioSchema.TrackNumber, probe.Tags.TrackNumber);
        AddInteger(properties, AudioSchema.TrackCount, probe.Tags.TrackCount);
        AddInteger(properties, AudioSchema.DiscNumber, probe.Tags.DiscNumber);
        AddInteger(properties, AudioSchema.DiscCount, probe.Tags.DiscCount);
        AddInteger(properties, AudioSchema.Year, probe.Tags.Year);
        AddInteger(properties, AudioSchema.Bitrate, probe.BitrateKbps);
        AddInteger(properties, AudioSchema.SampleRate, probe.SampleRateHz);
        AddInteger(properties, AudioSchema.Channels, probe.Channels);
        AddInteger(properties, AudioSchema.BitDepth, probe.BitDepth);

        if (probe.DurationSeconds is > 0)
        {
            // Rounded to milliseconds: enough to be exact for display and sorting, stable as a cache value.
            properties[AudioSchema.Duration] = Math.Round(probe.DurationSeconds.Value, 3);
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

    private static void AddInteger(IDictionary<string, object> properties, string key, int? number)
    {
        if (number is > 0)
        {
            properties[key] = number.Value;
        }
    }
}
