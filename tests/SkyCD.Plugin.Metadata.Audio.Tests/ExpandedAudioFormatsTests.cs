using SkyCD.SDK.Capabilities.Properties;
using System.Collections.Generic;
using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Metadata.Audio.Exceptions;
using SkyCD.Plugin.Metadata.Audio.Models;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.TestSupport;
using Xunit;

namespace SkyCD.Plugin.Metadata.Audio.Tests;

public sealed class ExpandedAudioFormatsTests
{
    [Theory]
    [InlineData("aac", "aac", "aac", false)]
    [InlineData("wav", "wav", null, true)]
    [InlineData("bwf", "wav", null, true)]
    [InlineData("aiff", "aiff", null, true)]
    [InlineData("wma", "wma", "wma", true)]
    [InlineData("ac3", "ac3", "ac3", false)]
    [InlineData("dts", "dts", "dts", false)]
    [InlineData("wv", "wv", "wavpack", true)]
    [InlineData("voc", "voc", "pcm_u8", false)]
    [InlineData("au", "au", "pcm_s16be", false)]
    [InlineData("opus", "ogg", "opus", true)]
    [InlineData("caf", "caf", "caf", true)]
    [InlineData("mp2", "mp2", "mp2", false)]
    public async Task ExtractsStreamFactsThroughThePlugin(
        string extension, string container, string? codec, bool hasTitle)
    {
        var audio = await ReadFixtureAsync(extension);
        var descriptor = new AudioMetadataPlugin().Descriptor;
        Assert.Contains("." + extension, descriptor.Extensions);
        Assert.Contains("." + extension, new AudioCoverArtPlugin().Descriptor.Extensions);

        var result = await AudioMetadataPluginTests.ExtractAsync(audio, "." + extension, null);

        Assert.Equal(container, AudioMetadataPluginTests.Text(result, KnownPropertyKeys.Container));
        Assert.Equal(codec, AudioMetadataPluginTests.Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(extension == "voc" ? 47619 : 48000,
            AudioMetadataPluginTests.Integer(result, KnownPropertyKeys.SampleRate));
        Assert.Equal(1, AudioMetadataPluginTests.Integer(result, KnownPropertyKeys.Channels));
        if (hasTitle)
        {
            Assert.Equal("Fixture Title", AudioMetadataPluginTests.Text(result, KnownPropertyKeys.Title));
        }
    }

    [Fact]
    public async Task Ape_ReportsStreamFactsFromTheDescriptorAndHeader()
    {
        var audio = new byte[128];
        "MAC "u8.CopyTo(audio);
        BinaryPrimitives.WriteUInt16LittleEndian(audio.AsSpan(4), 3990);
        BinaryPrimitives.WriteUInt32LittleEndian(audio.AsSpan(8), 52);
        BinaryPrimitives.WriteUInt32LittleEndian(audio.AsSpan(12), 24);
        BinaryPrimitives.WriteUInt16LittleEndian(audio.AsSpan(52), 2000);
        BinaryPrimitives.WriteUInt32LittleEndian(audio.AsSpan(56), 73728);
        BinaryPrimitives.WriteUInt32LittleEndian(audio.AsSpan(60), 48000);
        BinaryPrimitives.WriteUInt32LittleEndian(audio.AsSpan(64), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(audio.AsSpan(68), 24);
        BinaryPrimitives.WriteUInt16LittleEndian(audio.AsSpan(70), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(audio.AsSpan(72), 48000);

        var result = await AudioMetadataPluginTests.ExtractAsync(audio, ".ape", "audio/ape");

        Assert.Equal("ape", AudioMetadataPluginTests.Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal(48000, AudioMetadataPluginTests.Integer(result, KnownPropertyKeys.SampleRate));
        Assert.Equal(24, AudioMetadataPluginTests.Integer(result, KnownPropertyKeys.BitDepth));
        Assert.Equal(1, AudioMetadataPluginTests.Number(result, KnownPropertyKeys.Duration));
    }

    [Fact]
    public async Task AacWithAnId3Prefix_StillUsesTheAacReader()
    {
        var audio = Id3Tag().Concat(await ReadFixtureAsync("aac")).ToArray();

        var result = await AudioMetadataPluginTests.ExtractAsync(audio, ".mp3", "audio/mpeg");

        Assert.Equal("aac", AudioMetadataPluginTests.Text(result, KnownPropertyKeys.AudioCodec));
        Assert.Equal("Test Title", AudioMetadataPluginTests.Text(result, KnownPropertyKeys.Title));
    }

    [Fact]
    public async Task WavWithAnId3Chunk_ReturnsItsEmbeddedCover()
    {
        var wav = await ReadFixtureAsync("wav");
        var tag = Id3Tag();
        var audio = new byte[wav.Length + 8 + tag.Length + (tag.Length & 1)];
        wav.CopyTo(audio, 0);
        BinaryPrimitives.WriteInt32LittleEndian(audio.AsSpan(4), audio.Length - 8);
        "id3 "u8.CopyTo(audio.AsSpan(wav.Length));
        BinaryPrimitives.WriteInt32LittleEndian(audio.AsSpan(wav.Length + 4), tag.Length);
        tag.CopyTo(audio, wav.Length + 8);

        var result = await AudioMetadataPluginTests.GetCoverAsync(new AudioCoverArtPlugin(), ".wav", "audio/wav", new ByteArrayMetadataStream(audio), CancellationToken.None);

        var cover = Assert.IsType<MediaPreviewArtifact>(result);
        Assert.Equal("image/jpeg", cover.ContentType);
        Assert.Equal(AudioFixtures.JpegBytes, cover.Data.ToArray());
    }

    [Theory]
    [InlineData(".aac")]
    [InlineData(".wav")]
    [InlineData(".aiff")]
    [InlineData(".wma")]
    [InlineData(".ac3")]
    [InlineData(".dts")]
    [InlineData(".wv")]
    [InlineData(".ape")]
    [InlineData(".voc")]
    [InlineData(".au")]
    [InlineData(".opus")]
    public async Task RejectsNonAudioBytes(string extension)
    {
        await Assert.ThrowsAnyAsync<AudioDecodeException>(() =>
            AudioMetadataPluginTests.ExtractAsync(AudioFixtures.NotAudio(), extension, null));
    }

    private static Task<byte[]> ReadFixtureAsync(string extension) =>
        File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Fixtures", "sample." + extension));

    private static byte[] Id3Tag()
    {
        var mp3 = AudioFixtures.Mp3();
        var size = (mp3[6] << 21) | (mp3[7] << 14) | (mp3[8] << 7) | mp3[9];
        return mp3[..(10 + size)];
    }
}
