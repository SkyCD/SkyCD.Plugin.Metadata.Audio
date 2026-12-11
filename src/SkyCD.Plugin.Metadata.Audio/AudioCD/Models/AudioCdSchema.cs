using System.Collections.Generic;

namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Models;

/// <summary>Property keys and track extensions used by the audio CD gatherer.</summary>
public static class AudioCdSchema
{
    public const string Country = "Country";
    public const string Label = "Label";

    /// <summary>The MusicBrainz disc id computed from the table of contents.</summary>
    public const string MusicBrainzDiscId = "MusicBrainzDiscId";

    /// <summary>The freedb/CDDB disc id computed from the table of contents.</summary>
    public const string CddbDiscId = "CddbDiscId";

    /// <summary>Which online source supplied the disc details, for example <c>musicbrainz</c> or <c>gnudb</c>.</summary>
    public const string Source = "Source";

    /// <summary>The extension Windows uses for the virtual track entries of a mounted audio CD.</summary>
    public static readonly IReadOnlyList<string> TrackExtensions = [".cda"];
}
