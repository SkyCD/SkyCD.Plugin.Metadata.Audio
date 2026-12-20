using System.Collections.Generic;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Capabilities.Indexing;
using SkyCD.SDK.Capabilities.Networking;
using SkyCD.SDK.Capabilities.Logging;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Services;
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
    private const string TrackExtension = ".cda";

    public string SourceId => "SkyCD.Plugin.Metadata.Audio";
    public string DisplayName => "Audio Cd Metadata";
    public IReadOnlyList<string> SupportedExtensions => AudioCdSchema.TrackExtensions;

    public bool IsSupported(MetadataGatheringInput input) =>
        input.IndexQueue is not null &&
        input.MediaRoot is { Kind: MediaTargetKind.OpticalDisc or MediaTargetKind.Folder or MediaTargetKind.Volume };

    Task<MetadataGatheringResult> IMetadataGatherer.GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, CancellationToken cancellationToken) =>
        Task.FromResult(MetadataGatheringResult.Skip(SourceId));

    public async Task<MetadataGatheringResult> GatherAsync(MetadataTarget target,
        IDictionary<string, object> properties, MetadataGatheringInput input, CancellationToken cancellationToken)
    {
        if (input.IndexQueue is not { } queue || !IsSupported(input))
            return MetadataGatheringResult.Skip(SourceId);

        var root = input.MediaRoot!;
        var names = ReadTrackNames(root.Location, cancellationToken);
        if (root.Kind != MediaTargetKind.OpticalDisc && names.Length == 0)
            return MetadataGatheringResult.Skip(SourceId);

        var capture = await CaptureAsync(root, properties, input.Progress, cancellationToken)
            .ConfigureAwait(false);
        if (capture is null) return MetadataGatheringResult.Skip(SourceId);

        var namesByTrack = names.ToLookup(ReadTrackNumber);
        var tracks = capture.SelectMany(track =>
        {
            var matches = namesByTrack[ReadTrackNumber(track.Name)];
            return matches.Select(name => track with { Name = name }).DefaultIfEmpty(track);
        }).ToArray();
        queue.Enqueue(new IndexWorkItemSet(tracks));
        return MetadataGatheringResult.Success(SourceId);
    }

    private static string[] ReadTrackNames(string? location, CancellationToken cancellationToken)
    {
        if (location is null || !Path.IsPathFullyQualified(location) || !Directory.Exists(location)) return [];

        var names = new List<string>();
        try
        {
            var options = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive, AttributesToSkip = 0 };
            foreach (var path in Directory.EnumerateFiles(location, "*" + TrackExtension, options))
            {
                cancellationToken.ThrowIfCancellationRequested();
                names.Add(Path.GetFileName(path));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Device-only or no longer reachable; the TOC can still identify an optical root.
        }

        return names.ToArray();
    }

    private static bool IsTrackFile(string name) =>
        string.Equals(Path.GetExtension(name), TrackExtension, StringComparison.OrdinalIgnoreCase);

    private static int ReadTrackNumber(string name)
    {
        if (!IsTrackFile(name))
            return 0;

        var end = name.Length - TrackExtension.Length;
        var start = end;
        while (start > 0 && char.IsAsciiDigit(name[start - 1]))
            start--;

        return int.TryParse(name.AsSpan(start, end - start), NumberStyles.None,
            CultureInfo.InvariantCulture, out var number) ? number : 0;
    }

    private readonly IDiscTocReader tocReader;
    private readonly Func<AudioCdSettings, AudioCdMetadataResolver> resolverFactory;

    private readonly ILogger? logger;
    private readonly IPluginSettingsCollection<AudioCdSettingsRecord, string>? storedSettings;

    public AudioCdMetadataPlugin(IHttpClient http, ILogger? logger = null, IPluginDatabaseService? database = null)
        : this(new PlatformDiscTocReader(), settings => CreateResolver(settings, http))
    {
        this.logger = logger;
        storedSettings = database?.GetSettingsCollection<AudioCdSettingsRecord, string>();
    }

    public AudioCdMetadataPlugin(IDiscTocReader tocReader,
        Func<AudioCdSettings, AudioCdMetadataResolver> resolverFactory)
    {
        this.tocReader = tocReader;
        this.resolverFactory = resolverFactory;
    }

    private async Task<IReadOnlyList<IndexWorkItem>?> CaptureAsync(MediaTarget request, IDictionary<string, object> properties,
        IProgress<MediaProgress>? progress, CancellationToken cancellationToken)
    {
        var settings = AudioCdSettings.Parse(storedSettings?.Get().ToDictionary() ?? request.Settings);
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

        IReadOnlyList<IndexWorkItem>? capture;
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
