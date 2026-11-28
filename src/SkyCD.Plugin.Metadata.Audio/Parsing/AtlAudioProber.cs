using System;
using System.Linq;
using System.Threading;
using ATL;
using SkyCD.Plugin.Metadata.Audio.Exceptions;

namespace SkyCD.Plugin.Metadata.Audio.Parsing;

internal static class AtlAudioProber
{
    public static AudioProbe Probe(AudioSourceReader reader, string container, CancellationToken cancellationToken)
    {
        using var stream = new AudioSourceFile(reader, "source." + container, cancellationToken).ReadStream;
        var track = new Track(stream, "." + container);
        cancellationToken.ThrowIfCancellationRequested();
        if (track.AudioFormat.ID == Format.UNKNOWN_FORMAT.ID || !(track.DurationMs > 0) ||
            !(track.SampleRate is >= 1 and <= int.MaxValue))
        {
            throw new AudioDecodeException($"the {container} stream could not be read");
        }

        var probe = new AudioProbe
        {
            Container = container == "opus" ? "ogg" : container,
            Codec = container is "wav" or "aiff" ? null : container,
            DurationSeconds = track.DurationMs / 1000.0,
            SampleRateHz = (int)Math.Round(track.SampleRate),
            BitrateKbps = Positive(track.Bitrate),
            Channels = Positive(track.ChannelsArrangement?.NbChannels),
            BitDepth = Positive(track.BitDepth)
        };
        probe.Tags.AddTitle(track.Title.TrimEnd('\0'));
        probe.Tags.AddAlbum(track.Album.TrimEnd('\0'));
        foreach (var artist in track.Artist.Split(Settings.DisplayValueSeparator))
        {
            probe.Tags.AddArtist(artist.TrimEnd('\0'));
        }

        foreach (var artist in track.AlbumArtist.Split(Settings.DisplayValueSeparator))
        {
            probe.Tags.AddAlbumArtist(artist.TrimEnd('\0'));
        }

        foreach (var genre in track.Genre.Split(Settings.DisplayValueSeparator))
        {
            probe.Tags.AddGenre(genre.TrimEnd('\0'));
        }

        probe.Tags.SetTrack(Positive(track.TrackNumber), Positive(track.TrackTotal));
        probe.Tags.SetDisc(Positive(track.DiscNumber), Positive(track.DiscTotal));
        probe.Tags.SetYear(Positive(track.Year));
        probe.Tags.SetSource(track.MetadataFormats.FirstOrDefault()?.Name);

        foreach (var picture in track.EmbeddedPictures)
        {
            if (picture.PictureData is { Length: > 0 } data)
            {
                probe.Pictures.Add(new AudioPicture(picture.MimeType, data)
                {
                    IsFrontCover = picture.PicType == PictureInfo.PIC_TYPE.Front
                });
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        return probe;
    }

    private static int? Positive(int? value) => value is > 0 ? value : null;
}
