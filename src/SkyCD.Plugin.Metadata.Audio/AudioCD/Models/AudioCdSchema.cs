using SkyCD.SDK.Capabilities.Properties;
using System.Collections.Generic;
using SkyCD.SDK.Capabilities.Media;

namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Models;

/// <summary>
/// Stable schema identities, field keys and units published by the audio CD plugin. Keys and units are part of
/// the cached-data contract, so changing a field's meaning or unit requires a new schema version.
/// </summary>
public static class AudioCdSchema
{
    public const string DiscSchemaId = "skycd.audio-cd.disc";
    public const int DiscSchemaVersion = 2;

    public const string TrackSchemaId = "skycd.audio-cd.track";
    public const int TrackSchemaVersion = 2;

    public const string Album = KnownPropertyKeys.Album;
    public const string Artist = KnownPropertyKeys.Artist;
    public const string AlbumArtist = KnownPropertyKeys.AlbumArtist;
    public const string Year = KnownPropertyKeys.Year;
    public const string Genre = KnownPropertyKeys.Genre;
    public const string Country = "Country";
    public const string Label = "Label";
    public const string TrackCount = KnownPropertyKeys.TrackCount;

    /// <summary>The MusicBrainz disc id computed from the table of contents.</summary>
    public const string MusicBrainzDiscId = "MusicBrainzDiscId";

    /// <summary>The freedb/CDDB disc id computed from the table of contents.</summary>
    public const string CddbDiscId = "CddbDiscId";

    /// <summary>Which online source supplied the disc details, for example <c>musicbrainz</c> or <c>gnudb</c>.</summary>
    public const string Source = "Source";

    public const string Title = KnownPropertyKeys.Title;
    public const string TrackNumber = KnownPropertyKeys.TrackNumber;

    /// <summary>Track playing length in seconds.</summary>
    public const string Duration = KnownPropertyKeys.Duration;

    public static MediaMetadataSchema Disc { get; } = new(DiscSchemaId, DiscSchemaVersion,
    [
        new MediaMetadataField(Album),
        new MediaMetadataField(Artist),
        new MediaMetadataField(AlbumArtist),
        new MediaMetadataField(Year),
        new MediaMetadataField(Genre),
        new MediaMetadataField(Country),
        new MediaMetadataField(Label),
        new MediaMetadataField(TrackCount),
        new MediaMetadataField(MusicBrainzDiscId),
        new MediaMetadataField(CddbDiscId),
        new MediaMetadataField(Source),
        new MediaMetadataField(KnownPropertyKeys.CoverImage)
    ]);

    public static MediaMetadataSchema Track { get; } = new(TrackSchemaId, TrackSchemaVersion,
    [
        new MediaMetadataField(Title),
        new MediaMetadataField(Artist),
        new MediaMetadataField(Album),
        new MediaMetadataField(TrackNumber),
        new MediaMetadataField(Duration, "s"),
        new MediaMetadataField(KnownPropertyKeys.CoverImage)
    ]);

    /// <summary>The extension Windows uses for the virtual track entries of a mounted audio CD.</summary>
    public static readonly IReadOnlyList<string> TrackExtensions = [".cda"];
}
