using System.Collections.Generic;
using System;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Capabilities.Networking;
using SkyCD.SDK.Capabilities.Logging;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Exceptions;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Sources;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Export;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Models;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Parsing;

namespace SkyCD.Plugin.Metadata.Audio.AudioCD;

/// <summary>
/// Reads the table of contents of a mounted audio CD and identifies it through MusicBrainz or GnuDb. The
/// capability is discovered from assembly metadata, keeps the host responsive by bounding every request, and
/// answers null for offline mode, unreadable drives and unmatched discs.
/// </summary>
public sealed class AudioCdMetadataPlugin : IMetadataGatherer
{
    public string SourceId => "SkyCD.Plugin.Metadata.Audio";
    public string DisplayName => "Audio Cd Metadata";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.Target;
    public string TargetFileExtension => AudioCdSchema.TrackExtensions[0].TrimStart('.');
    public string TargetSchemaId => AudioCdSchema.DiscSchemaId;
    public int TargetSchemaVersion => AudioCdSchema.DiscSchemaVersion;
    public IReadOnlyList<string> TargetPropertyKeys => AudioCdSchema.DiscPropertyKeys;
    public string PartSchemaId => AudioCdSchema.TrackSchemaId;
    public int PartSchemaVersion => AudioCdSchema.TrackSchemaVersion;
    public IReadOnlyList<string> PartPropertyKeys => AudioCdSchema.TrackPropertyKeys;
    public IReadOnlyDictionary<string, string> PartUnits => AudioCdSchema.TrackUnits;

    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input,
        IDictionary<string, object> properties) => input.MediaRoot?.Kind == MediaTargetKind.OpticalDisc;

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (!IsSupported(target, input, properties))
            return MetadataGatheringResult.Skip(SourceId);

        var capture = await CaptureAsync(input.MediaRoot!, properties, input.Progress, cancellationToken)
            .ConfigureAwait(false);
        return capture is null
            ? MetadataGatheringResult.Skip(SourceId)
            : MetadataGatheringResult.Success(SourceId) with { TargetParts = capture };
    }

    private readonly IDiscTocReader tocReader;
    private readonly Func<AudioCdSettings, AudioCdMetadataResolver> resolverFactory;

    private readonly ILogger? logger;

    public AudioCdMetadataPlugin(IHttpClient http, ILogger? logger = null)
        : this(new PlatformDiscTocReader(), settings => CreateResolver(settings, http))
    {
        this.logger = logger;
    }

    public AudioCdMetadataPlugin(IDiscTocReader tocReader,
        Func<AudioCdSettings, AudioCdMetadataResolver> resolverFactory)
    {
        this.tocReader = tocReader;
        this.resolverFactory = resolverFactory;
    }

    private async Task<IReadOnlyList<MediaTargetPart>?> CaptureAsync(MediaTarget request, IDictionary<string, object> properties,
        IProgress<MediaProgress>? progress, CancellationToken cancellationToken)
    {
        var settings = AudioCdSettings.Parse(request.Settings);
        if (string.IsNullOrWhiteSpace(request.Location))
        {
            return null;
        }

        DiscToc? toc;
        try
        {
            toc = tocReader.Read(request.Location, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException ||
                                           !cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        if (toc is null || !toc.IsValid())
        {
            return null;
        }

        IReadOnlyList<MediaTargetPart>? capture;
        try
        {
            capture = await resolverFactory(settings).ResolveAsync(toc, settings, properties, cancellationToken, logger)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (exception is AudioCdTocException or AudioCdSourceException
                                               or AudioCdSettingsException)
        {
            return null;
        }

        if (capture is not null)
        {
            progress?.Report(new MediaProgress(1));
        }

        return capture;
    }

    private static AudioCdMetadataResolver CreateResolver(AudioCdSettings settings, IHttpClient http)
    {
        var timeout = TimeSpan.FromSeconds(settings.RequestTimeoutSeconds);
        return new AudioCdMetadataResolver(
            new MusicBrainzClient(http, timeout),
            new GnudbClient(http, timeout),
            new CoverArtArchiveClient(http, timeout),
            new AudioCdCoverRenderer());
    }
}
