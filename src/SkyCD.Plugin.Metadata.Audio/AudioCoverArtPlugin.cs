using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Audio.Models;
using SkyCD.Plugin.Metadata.Audio.Parsing;

namespace SkyCD.Plugin.Metadata.Audio;

/// <summary>
/// Publishes the embedded cover art of an audio source as a bounded preview artifact.
/// </summary>
/// <remarks>
/// The picture is passed through exactly as the container stored it, so the original artwork is never
/// re-encoded and no imaging dependency is needed. Art above <see cref="AudioPluginOptions.MaxCoverArtBytes"/>
/// yields no artifact rather than a failure: <see cref="KnownPropertyKeys.HasCoverArt"/> still reports that art
/// exists, so a host can say the cover was too large instead of implying there is none. Sources with no
/// embedded picture produce an empty artifact list, which is the explicit "no cover art" state.
/// </remarks>
public sealed class AudioCoverArtPlugin : IMetadataGatherer
{
    public string SourceId => OutputSchemaId;
    public string DisplayName => "Audio Cover Art";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.File;
    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.FileName is not null;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    private readonly AudioPluginOptions options;

    public AudioCoverArtPlugin()
        : this(AudioPluginOptions.Default)
    {
    }

    public AudioCoverArtPlugin(AudioPluginOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public string OutputSchemaId => AudioSchema.PreviewSchemaId;
    public int OutputSchemaVersion => AudioSchema.PreviewSchemaVersion;
    public IReadOnlyList<string> OutputPropertyKeys => AudioSchema.PreviewPropertyKeys;
    public IReadOnlyDictionary<string, string>? OutputUnits => null;
    public IReadOnlyList<string> SupportedExtensions => AudioSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => AudioSchema.ContentTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (!IsSupported(target, input, properties))
            return MetadataGatheringResult.Skip(SourceId);

        cancellationToken.ThrowIfCancellationRequested();
        if (!input.Stream.CanSeek)
            return MetadataGatheringResult.Skip(SourceId);

        var probe = await AudioProber.ProbeAsync(input, properties, options, cancellationToken).ConfigureAwait(false);
        input.Progress?.Report(new MediaProgress(0.9));

        var cover = probe.CoverArt;
        if (cover is null || cover.Data.Length == 0 || cover.Data.Length > options.MaxCoverArtBytes)
        {
            input.Progress?.Report(new MediaProgress(1));
            return MetadataGatheringResult.Skip(SourceId);
        }

        input.Progress?.Report(new MediaProgress(1));
        properties[KnownPropertyKeys.CoverImage] = new MediaPreviewArtifact(cover.ContentType, cover.Data);
        return MetadataGatheringResult.Success(SourceId);
    }
}
