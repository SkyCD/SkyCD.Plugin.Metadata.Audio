using SkyCD.SDK.Capabilities.Properties;
using System.Collections.Generic;
using System;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Audio.Exceptions;
using Xunit;
using SkyCD.Plugin.Metadata.Audio.Models;
using SkyCD.TestSupport;

namespace SkyCD.Plugin.Metadata.Audio.Tests;

public class AudioCoverArtPluginTests
{
    [Fact]
    public void Descriptor_SharesTheAudioTypesWithAMatchingPreviewSchema()
    {
        var descriptor = new AudioCoverArtPlugin();

        Assert.Equal(AudioSchema.Extensions, descriptor.SupportedExtensions);
        Assert.Equal("skycd.audio.preview", descriptor.OutputSchemaId);
        Assert.Equal(2, descriptor.OutputSchemaVersion);
        Assert.Equal(KnownPropertyKeys.CoverImage, Assert.Single(descriptor.OutputPropertyKeys));
    }

    [Fact]
    public async Task Mp3_ReturnsTheEmbeddedPictureUnmodified()
    {
        var result = await RenderAsync(AudioFixtures.Mp3(), ".mp3", "audio/mpeg");

        var artifact = Assert.IsType<MediaPreviewArtifact>(result);
        Assert.Equal("image/jpeg", artifact.ContentType);
        Assert.Equal(AudioFixtures.JpegBytes, artifact.Data.ToArray());
    }

    [Fact]
    public async Task Flac_ReturnsThePictureBlockUnmodified()
    {
        var result = await RenderAsync(AudioFixtures.Flac(), ".flac", "audio/flac");

        var artifact = Assert.IsType<MediaPreviewArtifact>(result);
        Assert.Equal("image/jpeg", artifact.ContentType);
        Assert.Equal(AudioFixtures.JpegBytes, artifact.Data.ToArray());
    }

    [Fact]
    public async Task Ogg_DecodesTheBase64PictureBlock()
    {
        var result = await RenderAsync(AudioFixtures.OggVorbis(), ".ogg", "audio/ogg");

        var artifact = Assert.IsType<MediaPreviewArtifact>(result);
        Assert.Equal("image/png", artifact.ContentType);
        Assert.Equal(AudioFixtures.PngBytes, artifact.Data.ToArray());
    }

    [Fact]
    public async Task M4a_ReturnsTheCoverAtom()
    {
        var result = await RenderAsync(AudioFixtures.M4a(), ".m4a", "audio/mp4");

        var artifact = Assert.IsType<MediaPreviewArtifact>(result);
        Assert.Equal("image/png", artifact.ContentType);
        Assert.Equal(AudioFixtures.PngBytes, artifact.Data.ToArray());
    }

    [Fact]
    public async Task SourceWithoutCoverArt_ReturnsNoArtifactRatherThanFailing()
    {
        var result = await RenderAsync(AudioFixtures.Mp3WithoutTags(), ".mp3", "audio/mpeg");

        Assert.Null(result);
    }

    [Fact]
    public async Task OversizedCoverArt_IsWithheldButStillReportedInMetadata()
    {
        var audio = AudioFixtures.Mp3();

        // The cover is withheld rather than truncated or re-encoded, so nothing misleading is stored...
        var preview = await AudioMetadataPluginTests.GetCoverAsync(new AudioCoverArtPlugin(new AudioPluginOptions(maxCoverArtBytes: 4)), ".mp3", "audio/mpeg", new ByteArrayMetadataStream(audio), CancellationToken.None);
        Assert.Null(preview);

        // ...and the metadata still says the source carries art, which is the honest "too large" state.
        var metadata = await AudioMetadataPluginTests.ExtractAsync(audio, ".mp3", "audio/mpeg");
        Assert.True(AudioMetadataPluginTests.Boolean(metadata, KnownPropertyKeys.HasCoverArt));
    }

    [Fact]
    public async Task CorruptSource_FailsWithADecodeError()
    {
        await Assert.ThrowsAnyAsync<AudioDecodeException>(
            () => RenderAsync(AudioFixtures.NotAudio(), ".mp3", "audio/mpeg"));
    }

    [Fact]
    public async Task CancelledToken_StopsBeforeReadingTheSource()
    {
        var audio = AudioFixtures.Mp3();
        var source = new ByteArrayMetadataStream(audio);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AudioMetadataPluginTests.GetCoverAsync(new AudioCoverArtPlugin(), ".mp3", "audio/mpeg", source, cancelled.Token));

        Assert.Equal(0, source.ChargedBytes);
    }

    private static async Task<MediaPreviewArtifact?> RenderAsync(byte[] audio, string extension, string contentType) =>
        await AudioMetadataPluginTests.GetCoverAsync(new AudioCoverArtPlugin(), extension, contentType, new ByteArrayMetadataStream(audio), CancellationToken.None);
}
