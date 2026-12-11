using SkyCD.SDK.Capabilities.Properties;
using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Audio.Exceptions;
using Xunit;
using SkyCD.Plugin.Metadata.Audio.Models;
using SkyCD.TestSupport;

namespace SkyCD.Plugin.Metadata.Audio.Tests;

public class AudioMetadataPluginTests
{
    [Fact]
    public void Descriptor_ClaimsTheDocumentedAudioTypesAndAVersionedSchema()
    {
        var descriptor = new AudioMetadataPlugin().Descriptor;

        Assert.Equal(AudioSchema.Extensions, descriptor.Extensions);
        Assert.Equal(AudioSchema.ContentTypes, descriptor.ContentTypes);
        Assert.Equal("skycd.audio.metadata", descriptor.Schema.Id);
        Assert.Equal(3, descriptor.Schema.Version);
        Assert.Contains(descriptor.Schema.Fields, field => field.Key == "MusicBrainzRecordingId");
        Assert.Contains(descriptor.Extensions, extension => extension == ".mp3");
        Assert.Contains(descriptor.Extensions, extension => extension == ".flac");
        Assert.Contains(descriptor.Extensions, extension => extension == ".ogg");
        Assert.Contains(descriptor.Extensions, extension => extension == ".m4a");
    }

    [Fact]
    public async Task Mp3_ReadsId3v2TagsAndStreamFacts()
    {
        var result = await ExtractAsync(AudioFixtures.Mp3(frameCount: 4), ".mp3", "audio/mpeg");

        Assert.Equal("Test Title", Text(result, KnownPropertyKeys.Title));
        Assert.Equal("Test Artist", Text(result, KnownPropertyKeys.Artist));
        Assert.Equal("Test Album", Text(result, KnownPropertyKeys.Album));
        Assert.Equal("Rock", Text(result, KnownPropertyKeys.Genre));
        Assert.Equal(3L, Integer(result, KnownPropertyKeys.TrackNumber));
        Assert.Equal(12L, Integer(result, KnownPropertyKeys.TrackCount));
        Assert.Equal(1L, Integer(result, KnownPropertyKeys.DiscNumber));
        Assert.Equal(2L, Integer(result, KnownPropertyKeys.DiscCount));
        Assert.Equal(2021L, Integer(result, KnownPropertyKeys.Year));

        Assert.Equal("mp3", Text(result, KnownPropertyKeys.Container));
        Assert.Equal("mp3", Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(44100L, Integer(result, KnownPropertyKeys.SampleRate));
        Assert.Equal(2L, Integer(result, KnownPropertyKeys.Channels));
        Assert.Equal(128L, Integer(result, KnownPropertyKeys.Bitrate));
        Assert.Equal("id3v2.3", Text(result, KnownPropertyKeys.TagSource));
        Assert.True(Boolean(result, KnownPropertyKeys.HasCoverArt));
    }

    [Fact]
    public async Task Mp3_DurationComesFromTheXingHeaderWhenPresent()
    {
        var result = await ExtractAsync(AudioFixtures.Mp3(frameCount: 100), ".mp3", "audio/mpeg");

        Assert.Equal(Math.Round(AudioFixtures.MpegDuration(100), 3), Number(result, KnownPropertyKeys.Duration));
    }

    [Fact]
    public async Task Mp3WithoutXing_FallsBackToAConstantBitrateEstimate()
    {
        var audio = AudioFixtures.Mp3(frameCount: 100, withXing: false, withId3v1: false);
        var result = await ExtractAsync(audio, ".mp3", "audio/mpeg");

        var duration = Number(result, KnownPropertyKeys.Duration);
        Assert.NotNull(duration);
        Assert.True(duration > 2.0 && duration < 3.2,
            $"The CBR estimate {duration}s is not near the true {AudioFixtures.MpegDuration(100):0.###}s.");
    }

    [Theory]
    [InlineData("short-info.mp3", 44100)]
    [InlineData("short-xing.mp3", 22050)]
    public async Task Mp3GaplessDurationMatchesDecodedSamples(string fixture, int sampleRate)
    {
        // Both FFmpeg-generated fixtures decode to two seconds of mono PCM.
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture);
        var result = await ExtractAsync(await File.ReadAllBytesAsync(path), ".mp3", "audio/mpeg");

        Assert.Equal(2, Number(result, KnownPropertyKeys.Duration));
        Assert.Equal(sampleRate, Integer(result, KnownPropertyKeys.SampleRate));
        Assert.Equal(1, Integer(result, KnownPropertyKeys.Channels));
    }

    // ISO-8859-1 cannot represent the coffee emoji, so that case uses a Latin-1-safe string; the point of the
    // theory is that each declared encoding round-trips, not that every encoding carries every code point.
    [Theory]
    [InlineData((byte)0x00, "Café Ünicode")]
    [InlineData((byte)0x01, "Café ☕ Ünicode")]
    [InlineData((byte)0x02, "Café ☕ Ünicode")]
    [InlineData((byte)0x03, "Café ☕ Ünicode")]
    public async Task Mp3_DecodesEveryId3v2TextEncoding(byte encoding, string expectedTitle)
    {
        // No ID3v1 tail here: it is Latin-1 only and would legitimately merge a lossy copy of the same text.
        var audio = AudioFixtures.Mp3(
            withId3v1: false, title: expectedTitle, artist: "Ærøskøbing", textEncoding: encoding);

        var result = await ExtractAsync(audio, ".mp3", "audio/mpeg");

        Assert.Equal(expectedTitle, Text(result, KnownPropertyKeys.Title));
        Assert.Equal("Ærøskøbing", Text(result, KnownPropertyKeys.Artist));
    }

    [Fact]
    public async Task Mp3_MergesRepeatedFramesIntoOneMultiValueField()
    {
        var audio = AudioFixtures.Mp3WithTwoArtists();

        var result = await ExtractAsync(audio, ".mp3", "audio/mpeg");

        Assert.Equal("First Artist; Second Artist", Text(result, KnownPropertyKeys.Artist));
    }

    [Fact]
    public async Task Mp3WithApeTags_ReadsApeItemsAndReportsApeAsTheSource()
    {
        var result = await ExtractAsync(AudioFixtures.Mp3WithApeTags(), ".mp3", "audio/mpeg");

        Assert.Equal("ape", Text(result, KnownPropertyKeys.TagSource));
        Assert.Equal("Ape Title", Text(result, KnownPropertyKeys.Title));
        Assert.Equal("Ape Artist", Text(result, KnownPropertyKeys.Artist));
        Assert.Equal("Ape Album", Text(result, KnownPropertyKeys.Album));
        Assert.Equal(2003L, Integer(result, KnownPropertyKeys.Year));
        Assert.Equal(4L, Integer(result, KnownPropertyKeys.TrackNumber));
        Assert.Equal(8L, Integer(result, KnownPropertyKeys.TrackCount));
    }

    [Fact]
    public async Task Mp3WithId3v1Only_ReadsTheTailTagsAndGenreName()
    {
        var result = await ExtractAsync(AudioFixtures.Mp3WithId3v1Only(), ".mp3", "audio/mpeg");

        Assert.Equal("Tail Title", Text(result, KnownPropertyKeys.Title));
        Assert.Equal("Tail Artist", Text(result, KnownPropertyKeys.Artist));
        Assert.Equal("Tail Album", Text(result, KnownPropertyKeys.Album));
        Assert.Equal(1999L, Integer(result, KnownPropertyKeys.Year));
        Assert.Equal(7L, Integer(result, KnownPropertyKeys.TrackNumber));
        Assert.Equal("Rock", Text(result, KnownPropertyKeys.Genre));
        Assert.Equal("id3v1", Text(result, KnownPropertyKeys.TagSource));
    }

    [Fact]
    public async Task Mp3WithoutTags_OmitsTagFieldsInsteadOfEmittingBlanks()
    {
        var result = await ExtractAsync(AudioFixtures.Mp3WithoutTags(), ".mp3", "audio/mpeg");

        Assert.Equal("none", Text(result, KnownPropertyKeys.TagSource));
        Assert.Null(Text(result, KnownPropertyKeys.Title));
        Assert.Null(Text(result, KnownPropertyKeys.Artist));
        Assert.Null(Integer(result, KnownPropertyKeys.Year));
        Assert.False(Boolean(result, KnownPropertyKeys.HasCoverArt));

        // Stream facts and provenance are always known, so they are always present.
        Assert.Equal("mp3", Text(result, KnownPropertyKeys.Container));
        Assert.Equal(44100L, Integer(result, KnownPropertyKeys.SampleRate));
    }

    [Fact]
    public async Task Flac_ReadsStreamInfoVorbisCommentsAndCoverArt()
    {
        var result = await ExtractAsync(
            AudioFixtures.Flac(sampleRate: 96000, channels: 6, bitDepth: 24, totalSamples: 960000),
            ".flac", "audio/flac");

        Assert.Equal("flac", Text(result, KnownPropertyKeys.Container));
        Assert.Equal("flac", Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(96000L, Integer(result, KnownPropertyKeys.SampleRate));
        Assert.Equal(6L, Integer(result, KnownPropertyKeys.Channels));
        Assert.Equal(24L, Integer(result, KnownPropertyKeys.BitDepth));
        Assert.Equal(10.0, Number(result, KnownPropertyKeys.Duration));

        Assert.Equal("Flac Title", Text(result, KnownPropertyKeys.Title));
        Assert.Equal("Flac Artist", Text(result, KnownPropertyKeys.Artist));
        Assert.Equal("Flac Album", Text(result, KnownPropertyKeys.Album));
        Assert.Equal("Ambient", Text(result, KnownPropertyKeys.Genre));
        Assert.Equal(5L, Integer(result, KnownPropertyKeys.TrackNumber));
        Assert.Equal(11L, Integer(result, KnownPropertyKeys.TrackCount));
        Assert.Equal(2L, Integer(result, KnownPropertyKeys.DiscNumber));
        Assert.Equal(3L, Integer(result, KnownPropertyKeys.DiscCount));
        Assert.Equal(2019L, Integer(result, KnownPropertyKeys.Year));
        Assert.Equal("vorbis-comment", Text(result, KnownPropertyKeys.TagSource));
        Assert.True(Boolean(result, KnownPropertyKeys.HasCoverArt));
    }

    [Theory]
    [InlineData(" 31C6FAF8-EA10-4725-B872-BA602A631197 ", "31c6faf8-ea10-4725-b872-ba602a631197")]
    [InlineData("not-a-recording-id", null)]
    [InlineData("00000000-0000-0000-0000-000000000000", null)]
    [InlineData(null, null)]
    public async Task Flac_EmitsOnlyValidRecordingIds(string? recordingId, string? expected)
    {
        const string releaseTrackId = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        (string Key, string Value)[] comments = recordingId is null
            ? [("MUSICBRAINZ_RELEASETRACKID", releaseTrackId)]
            : [("MUSICBRAINZ_RELEASETRACKID", releaseTrackId), ("MUSICBRAINZ_TRACKID", recordingId)];
        var result = await ExtractAsync(AudioFixtures.Flac(extraComments: comments), ".flac", "audio/flac");

        Assert.Equal(expected, Text(result, AudioSchema.MusicBrainzRecordingId));
    }

    [Fact]
    public async Task Ogg_ReadsIdentificationCommentsAndDurationFromTheFinalPage()
    {
        var result = await ExtractAsync(
            AudioFixtures.OggVorbis(sampleRate: 48000, channels: 2, totalSamples: 480000),
            ".ogg", "audio/ogg");

        Assert.Equal("ogg", Text(result, KnownPropertyKeys.Container));
        Assert.Equal("vorbis", Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(48000L, Integer(result, KnownPropertyKeys.SampleRate));
        Assert.Equal(2L, Integer(result, KnownPropertyKeys.Channels));
        Assert.Equal(128L, Integer(result, KnownPropertyKeys.Bitrate));
        Assert.Equal(10.0, Number(result, KnownPropertyKeys.Duration));

        Assert.Equal("Ogg Title", Text(result, KnownPropertyKeys.Title));
        Assert.Equal("Ogg Artist", Text(result, KnownPropertyKeys.Artist));
        Assert.Equal("Ogg Album", Text(result, KnownPropertyKeys.Album));
        Assert.Equal("vorbis-comment", Text(result, KnownPropertyKeys.TagSource));
        Assert.True(Boolean(result, KnownPropertyKeys.HasCoverArt));
    }

    [Fact]
    public async Task M4a_ReadsMovieHeaderSampleEntryAndItunesAtoms()
    {
        var result = await ExtractAsync(AudioFixtures.M4a(), ".m4a", "audio/mp4");

        Assert.Equal("mp4", Text(result, KnownPropertyKeys.Container));
        Assert.Equal("aac", Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(4.0, Number(result, KnownPropertyKeys.Duration));
        Assert.Equal(44100L, Integer(result, KnownPropertyKeys.SampleRate));
        Assert.Equal(2L, Integer(result, KnownPropertyKeys.Channels));
        Assert.Equal(16L, Integer(result, KnownPropertyKeys.BitDepth));

        Assert.Equal("M4a Title", Text(result, KnownPropertyKeys.Title));
        Assert.Equal("M4a Artist", Text(result, KnownPropertyKeys.Artist));
        Assert.Equal("M4a Album", Text(result, KnownPropertyKeys.Album));
        Assert.Equal("M4a Album Artist", Text(result, KnownPropertyKeys.AlbumArtist));
        Assert.Equal(6L, Integer(result, KnownPropertyKeys.TrackNumber));
        Assert.Equal(9L, Integer(result, KnownPropertyKeys.TrackCount));
        Assert.Equal(1L, Integer(result, KnownPropertyKeys.DiscNumber));
        Assert.Equal(2018L, Integer(result, KnownPropertyKeys.Year));
        Assert.Equal("itunes-atom", Text(result, KnownPropertyKeys.TagSource));
        Assert.True(Boolean(result, KnownPropertyKeys.HasCoverArt));
    }

    [Fact]
    public async Task M4aWithoutTags_ReportsNoTagsButKeepsStreamFacts()
    {
        var result = await ExtractAsync(AudioFixtures.M4a(withTags: false), ".m4a", "audio/mp4");

        Assert.Equal("none", Text(result, KnownPropertyKeys.TagSource));
        Assert.Null(Text(result, KnownPropertyKeys.Title));
        Assert.Equal(4.0, Number(result, KnownPropertyKeys.Duration));
        Assert.Equal(2L, Integer(result, KnownPropertyKeys.Channels));
    }

    [Fact]
    public async Task M4aAppleLossless_ReportsItsCodecRatherThanFailing()
    {
        var result = await ExtractAsync(AudioFixtures.M4a(codec: "alac", bitDepth: 24), ".m4a", "audio/mp4");

        Assert.Equal("alac", Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(24L, Integer(result, KnownPropertyKeys.BitDepth));
    }

    [Fact]
    public async Task NumericId3Genre_IsResolvedToItsName()
    {
        var audio = AudioFixtures.Mp3(genre: "(17)");

        var result = await ExtractAsync(audio, ".mp3", "audio/mpeg");

        Assert.Equal("Rock", Text(result, KnownPropertyKeys.Genre));
    }

    [Theory]
    [InlineData("mp3", "audio/mpeg")]
    [InlineData("flac", "audio/flac")]
    [InlineData("ogg", "audio/ogg")]
    [InlineData("m4a", "audio/mp4")]
    public async Task ContainerIsDetectedFromBytes_EvenWithAWrongExtension(string fileName, string contentType)
    {
        var audio = fileName switch
        {
            "mp3" => AudioFixtures.Mp3(),
            "flac" => AudioFixtures.Flac(),
            "ogg" => AudioFixtures.OggVorbis(),
            _ => AudioFixtures.M4a()
        };

        // Catalogued with the wrong extension but the right MIME type: the bytes still decide.
        var result = await ExtractAsync(audio, ".unknown", contentType);

        Assert.Equal(fileName == "m4a" ? "mp4" : fileName, Text(result, KnownPropertyKeys.Container));
    }

    [Theory]
    [InlineData(".mp3", "audio/mpeg")]
    [InlineData(".flac", "audio/flac")]
    [InlineData(".ogg", "audio/ogg")]
    [InlineData(".m4a", "audio/mp4")]
    public async Task NonAudioBytes_FailWithADecodeErrorForEachClaimedExtension(string extension, string contentType)
    {
        // A file catalogued as audio whose bytes match no container must fail, not report an empty result.
        await Assert.ThrowsAnyAsync<AudioDecodeException>(
            () => ExtractAsync(AudioFixtures.NotAudio(), extension, contentType));
    }

    [Theory]
    [InlineData(".mp3", "audio/mpeg")]
    [InlineData(".flac", "audio/flac")]
    [InlineData(".ogg", "audio/ogg")]
    [InlineData(".m4a", "audio/mp4")]
    public async Task TruncatedContainers_FailWithADecodeError(string extension, string contentType)
    {
        var audio = extension switch
        {
            ".mp3" => AudioFixtures.Mp3(),
            ".flac" => AudioFixtures.Flac(),
            ".ogg" => AudioFixtures.OggVorbis(),
            _ => AudioFixtures.M4a()
        };

        await Assert.ThrowsAnyAsync<AudioDecodeException>(
            () => ExtractAsync(AudioFixtures.HeaderOnly(audio, 16), extension, contentType));
    }

    [Fact]
    public async Task EmptySource_FailsWithADecodeError()
    {
        await Assert.ThrowsAnyAsync<AudioDecodeException>(() => ExtractAsync([], ".mp3", "audio/mpeg"));
    }

    [Fact]
    public async Task CancelledToken_StopsBeforeReadingTheSource()
    {
        var audio = AudioFixtures.Mp3();
        var source = new ByteArrayMetadataStream(audio);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GatherAsync(new AudioMetadataPlugin(), ".mp3", "audio/mpeg", source, cancelled.Token));

        Assert.Equal(0, source.ChargedBytes);
    }

    [Fact]
    public async Task TagReading_OnlyTouchesTheHeadAndTailOfALargeFile()
    {
        // A FLAC whose audio payload dwarfs its metadata: reading tags must not charge for the whole file.
        var audio = AudioFixtures.Flac(audioBytes: 8 * 1024 * 1024);
        var source = new ByteArrayMetadataStream(audio);

        var result = await GatherAsync(new AudioMetadataPlugin(), ".flac", "audio/flac", source, CancellationToken.None);

        Assert.Equal("Flac Title", Text(result, KnownPropertyKeys.Title));
        Assert.True(source.ChargedBytes < audio.Length / 4,
            $"Tag reading charged {source.ChargedBytes} of {audio.Length} bytes; it should stay near the header.");
    }

    [Fact]
    public async Task ExhaustedHostBudget_SurfacesAsAProviderFailure()
    {
        var audio = AudioFixtures.Mp3();
        var source = new ByteArrayMetadataStream(audio, budget: 4);

        await Assert.ThrowsAsync<InvalidOperationException>(() => GatherAsync(new AudioMetadataPlugin(), ".mp3", "audio/mpeg", source, CancellationToken.None));
    }

    [Fact]
    public async Task EveryReturnedValue_ConformsToTheDeclaredSchema()
    {
        var schema = AudioSchema.Metadata;

        foreach (var audio in new[]
                 {
                     AudioFixtures.Mp3(), AudioFixtures.Flac(), AudioFixtures.OggVorbis(), AudioFixtures.M4a()
                 })
        {
            var result = await ExtractAsync(audio, ".mp3", null);

            Assert.NotEmpty(result);
            Assert.All(result.Keys, key => Assert.Contains(schema.Fields, field => field.Key == key));
        }
    }

    [Fact]
    public async Task Extraction_LeavesTheSourceBytesUnchanged()
    {
        var audio = AudioFixtures.Mp3();
        var before = (byte[])audio.Clone();

        await ExtractAsync(audio, ".mp3", "audio/mpeg");

        Assert.Equal(before, audio);
    }

    internal static Task<Dictionary<string, object>> ExtractAsync(byte[] audio, string extension, string? contentType) =>
        GatherAsync(new AudioMetadataPlugin(), extension, contentType, new ByteArrayMetadataStream(audio), CancellationToken.None);

    internal static async Task<MediaPreviewArtifact?> GetCoverAsync(AudioCoverArtPlugin plugin, string extension,
        string? contentType, ByteArrayMetadataStream source, CancellationToken token)
    {
        var properties = await GatherAsync(plugin, extension, contentType, source, token);
        return properties.GetValueOrDefault(KnownPropertyKeys.CoverImage) as MediaPreviewArtifact;
    }

    private static async Task<Dictionary<string, object>> GatherAsync(IMetadataGatherer gatherer, string extension,
        string? contentType, ByteArrayMetadataStream source, CancellationToken token)
    {
        using (source)
        using (var input = new MetadataGatheringInput("fixture" + extension, source))
        {
            var properties = new Dictionary<string, object>();
            if (contentType is not null) properties[KnownPropertyKeys.MimeType] = contentType;
            await gatherer.GatherAsync(MetadataTarget.FilePath("fixture" + extension), properties, input, token);
            properties.Remove(KnownPropertyKeys.MimeType);
            return properties;
        }
    }

    internal static string? Text(Dictionary<string, object> properties, string key) =>
        properties.GetValueOrDefault(key) as string;

    internal static long? Integer(Dictionary<string, object> properties, string key) =>
        properties.TryGetValue(key, out var value) ? Convert.ToInt64(value) : null;

    internal static double? Number(Dictionary<string, object> properties, string key) =>
        properties.GetValueOrDefault(key) as double?;
    internal static bool? Boolean(Dictionary<string, object> properties, string key) =>
        properties.GetValueOrDefault(key) as bool?;
}
