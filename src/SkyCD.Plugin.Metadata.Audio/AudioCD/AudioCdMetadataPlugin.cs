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
public sealed class AudioCdMetadataPlugin : IMetadataGatherer, IPluginLoggerConsumer
{
    public string SourceId => "SkyCD.Plugin.Metadata.Audio";
    public string DisplayName => "Audio Cd Metadata";
    public MetadataGatheringScope Scopes => MetadataGatheringScope.Target;
    public MediaTargetDescriptor TargetDescriptor => Descriptor;

    public bool IsSupported(MetadataTarget target, MetadataGatheringInput input) =>
        input.MediaRoot is { } mediaRoot && Supports(mediaRoot);

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, string> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Success(SourceId, null, NoFacts));

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, string> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        var data = await CaptureAsync(input.MediaRoot!, input.Progress, cancellationToken).ConfigureAwait(false);
        return new MetadataGatheringResult(SourceId, null, true, NoFacts, null) { TargetCapture = data };
    }

    private static readonly IReadOnlyDictionary<string, string> NoFacts = new Dictionary<string, string>();

    private readonly IDiscTocReader tocReader;
    private readonly Func<AudioCdSettings, AudioCdMetadataResolver> resolverFactory;

    private IPluginLogger? logger;

    public void InitializeLogger(IPluginLogger logger) => this.logger = logger;

    public AudioCdMetadataPlugin(IHttpClient http)
        : this(new PlatformDiscTocReader(), settings => CreateResolver(settings, http))
    {
    }

    public AudioCdMetadataPlugin(IDiscTocReader tocReader,
        Func<AudioCdSettings, AudioCdMetadataResolver> resolverFactory)
    {
        this.tocReader = tocReader;
        this.resolverFactory = resolverFactory;
    }

    public MediaTargetDescriptor Descriptor =>
        new(PrimaryExtension: AudioCdSchema.TrackExtensions[0].TrimStart('.'));

    public bool Supports(MediaTarget target) => target.Kind == MediaTargetKind.OpticalDisc;

    public async Task<MediaTargetCapture?> CaptureAsync(MediaTarget request,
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

        MediaTargetCapture? capture;
        try
        {
            capture = await resolverFactory(settings).ResolveAsync(toc, settings, cancellationToken, logger)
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
