using System.Collections.Generic;
using System.Globalization;
using SkyCD.SDK.Database.Collections;

namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Models;

public sealed record AudioCdSettingsRecord : IModel<string>
{
    public string Id => "settings";
    public string Sources { get; init; } = AudioCdSettings.Default.ToSettings()[AudioCdSettings.SourcesKey]!;
    public bool DiscArtistTags { get; init; } = AudioCdSettings.Default.DiscArtistTags;
    public bool TrackArtistTags { get; init; } = AudioCdSettings.Default.TrackArtistTags;
    public bool DiscCovers { get; init; } = AudioCdSettings.Default.DiscCovers;
    public bool TrackCovers { get; init; } = AudioCdSettings.Default.TrackCovers;
    public int DiscCoverSize { get; init; } = AudioCdSettings.Default.DiscCoverSize;
    public int TrackCoverSize { get; init; } = AudioCdSettings.Default.TrackCoverSize;
    public bool Offline { get; init; } = AudioCdSettings.Default.Offline;
    public int RequestTimeoutSeconds { get; init; } = AudioCdSettings.Default.RequestTimeoutSeconds;

    public IReadOnlyDictionary<string, string?> ToDictionary() => new Dictionary<string, string?>
    {
        [AudioCdSettings.SourcesKey] = Sources,
        [AudioCdSettings.DiscArtistTagsKey] = DiscArtistTags.ToString(),
        [AudioCdSettings.TrackArtistTagsKey] = TrackArtistTags.ToString(),
        [AudioCdSettings.DiscCoversKey] = DiscCovers.ToString(),
        [AudioCdSettings.TrackCoversKey] = TrackCovers.ToString(),
        [AudioCdSettings.DiscCoverSizeKey] = DiscCoverSize.ToString(CultureInfo.InvariantCulture),
        [AudioCdSettings.TrackCoverSizeKey] = TrackCoverSize.ToString(CultureInfo.InvariantCulture),
        [AudioCdSettings.OfflineKey] = Offline.ToString(),
        [AudioCdSettings.RequestTimeoutSecondsKey] = RequestTimeoutSeconds.ToString(CultureInfo.InvariantCulture),
    };

    public static AudioCdSettingsRecord From(IReadOnlyDictionary<string, string?> values)
    {
        var normalized = AudioCdSettings.Parse(values);
        values = normalized.ToSettings();
        return new AudioCdSettingsRecord
        {
            Sources = values[AudioCdSettings.SourcesKey]!,
            DiscArtistTags = normalized.DiscArtistTags,
            TrackArtistTags = normalized.TrackArtistTags,
            DiscCovers = normalized.DiscCovers,
            TrackCovers = normalized.TrackCovers,
            DiscCoverSize = normalized.DiscCoverSize,
            TrackCoverSize = normalized.TrackCoverSize,
            Offline = normalized.Offline,
            RequestTimeoutSeconds = normalized.RequestTimeoutSeconds,
        };
    }
}
