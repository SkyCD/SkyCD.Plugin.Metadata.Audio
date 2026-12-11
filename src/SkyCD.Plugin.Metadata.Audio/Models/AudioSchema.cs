using System;
using SkyCD.SDK.Capabilities.Properties;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Media;

namespace SkyCD.Plugin.Metadata.Audio.Models;

/// <summary>
/// Stable schema identities, field keys and source types published by the audio plugin. Field keys and units
/// are part of the cached-data contract: changing the meaning or unit of a field requires a new schema
/// version, because the host keys stored results by schema id and version.
/// </summary>
public static class AudioSchema
{
    public const string MetadataSchemaId = "skycd.audio.metadata";
    public const int MetadataSchemaVersion = 3;

    public const string PreviewSchemaId = "skycd.audio.preview";
    public const int PreviewSchemaVersion = 2;

    public const string MusicBrainzRecordingId = "MusicBrainzRecordingId";

    /// <summary>
    /// Extensions the plugin claims. <c>.mp4</c> is deliberately absent: that container is claimed by the
    /// video plugin, so an M4A has to be catalogued with an audio extension or MIME type.
    /// </summary>
    public static readonly IReadOnlyList<string> Extensions =
    [
        ".mp3", ".flac", ".ogg", ".oga", ".m4a", ".m4b", ".aac", ".adts", ".opus", ".alac",
        ".wav", ".wave", ".bwf", ".bwav", ".aif", ".aiff", ".aifc", ".wma", ".ac3", ".dts",
        ".wv", ".ape", ".voc", ".au", ".snd", ".caf", ".mp1", ".mp2"
    ];

    public static readonly IReadOnlyList<string> ContentTypes =
    [
        "audio/mpeg", "audio/mp3", "audio/flac", "audio/x-flac",
        "audio/ogg", "application/ogg", "audio/mp4", "audio/x-m4a", "audio/opus",
        "audio/aac", "audio/aacp", "audio/x-aac", "audio/wav", "audio/wave", "audio/x-wav",
        "audio/vnd.wave", "audio/aiff", "audio/x-aiff", "audio/x-ms-wma", "audio/ac3", "audio/vnd.dts",
        "audio/wavpack", "audio/x-wavpack", "audio/ape", "audio/x-ape", "audio/x-voc",
        "audio/basic", "audio/x-au", "audio/x-caf"
    ];

    public static readonly IReadOnlyDictionary<string, string> MetadataUnits = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [KnownPropertyKeys.Duration] = "s",
        [KnownPropertyKeys.Bitrate] = "kbps",
        [KnownPropertyKeys.SampleRate] = "Hz",
        [KnownPropertyKeys.BitDepth] = "bit"
    };
    public static readonly IReadOnlyList<string> MetadataPropertyKeys = [
        KnownPropertyKeys.Title,
        KnownPropertyKeys.Artist,
        KnownPropertyKeys.Album,
        KnownPropertyKeys.AlbumArtist,
        KnownPropertyKeys.Genre,
        MusicBrainzRecordingId,
        KnownPropertyKeys.TrackNumber,
        KnownPropertyKeys.TrackCount,
        KnownPropertyKeys.DiscNumber,
        KnownPropertyKeys.DiscCount,
        KnownPropertyKeys.Year,
        KnownPropertyKeys.Duration,
        KnownPropertyKeys.Bitrate,
        KnownPropertyKeys.SampleRate,
        KnownPropertyKeys.Channels,
        KnownPropertyKeys.BitDepth,
        KnownPropertyKeys.AudioCodec,
        KnownPropertyKeys.Container,
        KnownPropertyKeys.HasCoverArt,
        KnownPropertyKeys.TagSource
    ];

    /// <summary>Preview results carry the embedded picture itself rather than values, so the schema is identity only.</summary>
    public static readonly IReadOnlyList<string> PreviewPropertyKeys = [KnownPropertyKeys.CoverImage];
}
