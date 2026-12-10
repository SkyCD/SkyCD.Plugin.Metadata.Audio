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

    public const string Title = KnownPropertyKeys.Title;
    public const string Artist = KnownPropertyKeys.Artist;
    public const string Album = KnownPropertyKeys.Album;
    public const string AlbumArtist = KnownPropertyKeys.AlbumArtist;
    public const string Genre = KnownPropertyKeys.Genre;
    public const string MusicBrainzRecordingId = "MusicBrainzRecordingId";
    public const string TrackNumber = KnownPropertyKeys.TrackNumber;
    public const string TrackCount = KnownPropertyKeys.TrackCount;
    public const string DiscNumber = KnownPropertyKeys.DiscNumber;
    public const string DiscCount = KnownPropertyKeys.DiscCount;
    public const string Year = KnownPropertyKeys.Year;

    /// <summary>Playback length in seconds.</summary>
    public const string Duration = KnownPropertyKeys.Duration;

    public const string Bitrate = KnownPropertyKeys.Bitrate;
    public const string SampleRate = KnownPropertyKeys.SampleRate;
    public const string Channels = KnownPropertyKeys.Channels;
    public const string BitDepth = KnownPropertyKeys.BitDepth;

    /// <summary>Codec of the audio stream, for example <c>mp3</c>, <c>flac</c>, <c>vorbis</c> or <c>aac</c>.</summary>
    public const string AudioCodec = KnownPropertyKeys.AudioCodec;

    /// <summary>Container detected from the bytes rather than the file name, for example <c>mp3</c> or <c>mp4</c>.</summary>
    public const string Container = KnownPropertyKeys.Container;

    public const string HasCoverArt = KnownPropertyKeys.HasCoverArt;

    /// <summary>Where the tags came from, for example <c>id3v2.3</c>, <c>id3v1</c>, <c>vorbis-comment</c> or <c>itunes-atom</c>.</summary>
    public const string TagSource = KnownPropertyKeys.TagSource;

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

    public static MediaMetadataSchema Metadata { get; } = new(MetadataSchemaId, MetadataSchemaVersion,
    [
        new MediaMetadataField(Title),
        new MediaMetadataField(Artist),
        new MediaMetadataField(Album),
        new MediaMetadataField(AlbumArtist),
        new MediaMetadataField(Genre),
        new MediaMetadataField(MusicBrainzRecordingId),
        new MediaMetadataField(TrackNumber),
        new MediaMetadataField(TrackCount),
        new MediaMetadataField(DiscNumber),
        new MediaMetadataField(DiscCount),
        new MediaMetadataField(Year),
        new MediaMetadataField(Duration, "s"),
        new MediaMetadataField(Bitrate, "kbps"),
        new MediaMetadataField(SampleRate, "Hz"),
        new MediaMetadataField(Channels),
        new MediaMetadataField(BitDepth, "bit"),
        new MediaMetadataField(AudioCodec),
        new MediaMetadataField(Container),
        new MediaMetadataField(HasCoverArt),
        new MediaMetadataField(TagSource)
    ]);

    /// <summary>Preview results carry the embedded picture itself rather than values, so the schema is identity only.</summary>
    public static MediaMetadataSchema Preview { get; } = new(PreviewSchemaId, PreviewSchemaVersion, [new MediaMetadataField(KnownPropertyKeys.CoverImage)]);
}
