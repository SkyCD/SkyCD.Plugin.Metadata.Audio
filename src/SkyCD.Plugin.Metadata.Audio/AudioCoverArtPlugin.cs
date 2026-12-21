using SkyCD.SDK.Database.Catalog.Properties;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Scanning.Metadata.Gathering;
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
public sealed class AudioCoverArtPlugin : IMetadataGathererCapability
{
    public string SourceId => AudioSchema.PreviewSchemaId;
    public string DisplayName => "Audio Cover Art";
    public bool IsSupported(MetadataGatheringInput input) =>
        input.MatchesFile(SupportedExtensions, SupportedContentTypes);

    private readonly AudioPluginOptions options;

    public AudioCoverArtPlugin()
        : this(AudioPluginOptions.Default)
    {
    }

    public AudioCoverArtPlugin(AudioPluginOptions options)
    {
        this.options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public IReadOnlyList<string> SupportedExtensions => AudioSchema.Extensions;
    public IReadOnlyList<string> SupportedContentTypes => AudioSchema.ContentTypes;
    public int GatheringPriority => 0;
    public bool IsOptIn => false;

    public async Task<MetadataGatheringResult> GatherAsync(MetadataGatheringInput input, IDictionary<string, object> properties,
        CancellationToken cancellationToken)
    {
        if (input.FileName is null)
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
        properties[KnownPropertyKeys.CoverImage] = cover.Data;
        return MetadataGatheringResult.Success(SourceId);
    }
}
