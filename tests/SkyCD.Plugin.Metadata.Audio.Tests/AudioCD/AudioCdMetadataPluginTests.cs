using SkyCD.SDK.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SkiaSharp;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.SDK.Capabilities.Indexing;
using SkyCD.Plugin.Metadata.Audio.AudioCD;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Sources;
using Xunit;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Export;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Models;

namespace SkyCD.Plugin.Metadata.Audio.Tests.AudioCD;

public sealed class AudioCdMetadataPluginTests
{
    [Fact]
    public async Task MatchedDisc_ProducesDiscAndTrackValues()
    {
        var capture = await CaptureAsync(AudioCdSettings.Default, mb: AudioCdFixtures.MusicBrainzMetadata());

        Assert.NotNull(capture);
        Assert.Equal("SkyCD.Plugin.Metadata.Audio", capture.SchemaId);
        Assert.Equal("Test Album", Text(capture.Properties, KnownPropertyKeys.Album));
        Assert.Equal("Test Artist", Text(capture.Properties, KnownPropertyKeys.Artist));
        Assert.Equal("Test Artist", Text(capture.Properties, KnownPropertyKeys.AlbumArtist));
        Assert.Equal(1999L, Integer(capture.Properties, KnownPropertyKeys.Year));
        Assert.Equal(6L, Integer(capture.Properties, KnownPropertyKeys.TrackCount));
        Assert.Equal("49HHV7Eb8UKF3aQiNmu1GR8vKTY-", Text(capture.Properties, AudioCdSchema.MusicBrainzDiscId));
        Assert.Equal("musicbrainz", Text(capture.Properties, AudioCdSchema.Source));

        Assert.Equal(6, capture.Parts.Count);
        Assert.Equal("Track01.cda", capture.Parts[0].Name);
        Assert.Equal("Opening", Text(capture.Parts[0].Properties, KnownPropertyKeys.Title));
        Assert.Equal(1L, Integer(capture.Parts[0].Properties, KnownPropertyKeys.TrackNumber));
        Assert.Equal(Math.Round((15363 - 150) / 75d, 3), Number(capture.Parts[0].Properties, KnownPropertyKeys.Duration));
        Assert.Equal("Test Album", Text(capture.Parts[0].Properties, KnownPropertyKeys.Album));
    }

    [Fact]
    public async Task ScannedFolder_MatchesTracksByNumberAndKeepsCatalogNames()
    {
        var directory = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, $"disc-{Guid.NewGuid():N}"));
        try
        {
            foreach (var name in new[] { "Audio Track 1.CDA", "Track03.cda", "Track99.cda", "Track02.mp3" })
                File.WriteAllText(Path.Combine(directory.FullName, name), string.Empty);

            var capture = await CaptureAsync(AudioCdSettings.Default, mb: AudioCdFixtures.MusicBrainzMetadata(),
                root: new MetadataGatheringInput { Path = directory.FullName });

            Assert.NotNull(capture);
            Assert.Equal("Test Album", Text(capture.Properties, KnownPropertyKeys.Album));
            Assert.Equal("Audio Track 1.CDA", capture.Parts[0].Name);
            Assert.Equal("Track03.cda", capture.Parts[2].Name);
            Assert.DoesNotContain(capture.Parts, track => track.Name is "Track99.cda" or "Track02.mp3");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task OpticalRootWithoutScannedFiles_StillProducesDiscMetadata()
    {
        var capture = await CaptureAsync(AudioCdSettings.Default, mb: AudioCdFixtures.MusicBrainzMetadata(),
            root: ScannedDisc());

        Assert.NotNull(capture);
        Assert.Equal("Test Album", Text(capture.Properties, KnownPropertyKeys.Album));
        Assert.Equal(6, capture.Parts.Count);
    }

    [Fact]
    public async Task DiscAndTrackArtistTags_AreGatedIndependently()
    {
        var withoutDiscArtist = await CaptureAsync(
            AudioCdSettings.Parse(AudioCdFixtures.Settings((AudioCdSettings.DiscArtistTagsKey, "false"))),
            mb: AudioCdFixtures.MusicBrainzMetadata());
        var withoutTrackArtist = await CaptureAsync(
            AudioCdSettings.Parse(AudioCdFixtures.Settings((AudioCdSettings.TrackArtistTagsKey, "false"))),
            mb: AudioCdFixtures.MusicBrainzMetadata());

        Assert.Null(Find(withoutDiscArtist!.Properties, KnownPropertyKeys.Artist));
        Assert.Null(Find(withoutDiscArtist.Properties, KnownPropertyKeys.AlbumArtist));
        Assert.Equal("Test Artist", Text(withoutDiscArtist.Parts[0].Properties, KnownPropertyKeys.Artist));

        Assert.NotNull(Find(withoutTrackArtist!.Properties, KnownPropertyKeys.Artist));
        Assert.Null(Find(withoutTrackArtist.Parts[0].Properties, KnownPropertyKeys.Artist));
    }

    [Fact]
    public async Task Covers_AreIndependentlyEnabledAndSized()
    {
        var mb = AudioCdFixtures.MusicBrainzMetadata();
        var capture = await CaptureAsync(AudioCdSettings.Parse(AudioCdFixtures.Settings(
            (AudioCdSettings.DiscCoverSizeKey, "100"),
            (AudioCdSettings.TrackCoverSizeKey, "50"))), mb: mb);

        Assert.NotNull(Cover(capture!.Properties));
        Assert.All(capture.Parts, track => Assert.NotNull(Cover(track.Properties)));
        Assert.Equal(100, LongestEdge(Cover(capture.Properties)!));
        Assert.Equal(50, LongestEdge(Cover(capture.Parts[0].Properties)!));
    }

    [Fact]
    public async Task DisabledCovers_SkipTheDownload()
    {
        var cover = new FakeCoverArtLookup(AudioCdFixtures.CoverPng(300));
        var capture = await CaptureAsync(AudioCdSettings.Parse(AudioCdFixtures.Settings(
            (AudioCdSettings.DiscCoversKey, "false"),
            (AudioCdSettings.TrackCoversKey, "false"))), mb: AudioCdFixtures.MusicBrainzMetadata(), cover: cover);

        Assert.NotNull(capture);
        Assert.Null(Cover(capture.Properties));
        Assert.All(capture.Parts, track => Assert.Null(Cover(track.Properties)));
        Assert.Equal(0, cover.Calls);
    }

    [Fact]
    public async Task MissingArtwork_StillImportsTheDisc()
    {
        var capture = await CaptureAsync(AudioCdSettings.Default, mb: AudioCdFixtures.MusicBrainzMetadata(),
            cover: new FakeCoverArtLookup());

        Assert.NotNull(capture);
        Assert.Null(Cover(capture.Properties));
    }

    [Fact]
    public async Task OfflineMode_IdentifiesNothingAndMakesNoRequests()
    {
        var mb = new FakeMusicBrainzLookup(AudioCdFixtures.MusicBrainzMetadata());
        var capture = await CaptureAsync(
            AudioCdSettings.Parse(AudioCdFixtures.Settings((AudioCdSettings.OfflineKey, "true"))),
            musicBrainz: mb, metadata: AudioCdFixtures.MusicBrainzMetadata());

        Assert.Null(capture);
        Assert.Equal(0, mb.Calls);
    }

    [Fact]
    public async Task UnmatchedDisc_ReturnsNull()
    {
        Assert.Null(await CaptureAsync(AudioCdSettings.Default, mb: null, gnu: null));
    }

    [Fact]
    public async Task UnreachableSource_FallsThroughToTheNextSource()
    {
        var mb = new FakeMusicBrainzLookup((_, _) => throw new HttpRequestExceptionLike());
        var gnu = new FakeGnuDbLookup(AudioCdFixtures.GnuDbMetadata());

        var capture = await CaptureAsync(AudioCdSettings.Default, mb: null, gnu: AudioCdFixtures.GnuDbMetadata(),
            musicBrainz: mb, gnuDb: gnu);

        Assert.NotNull(capture);
        Assert.Equal("gnudb", Text(capture.Properties, AudioCdSchema.Source));
        Assert.Equal(1, mb.Calls);
        Assert.Equal(1, gnu.Calls);
    }

    [Fact]
    public async Task InvalidToc_ReturnsNull()
    {
        var plugin = CreatePlugin(new FakeDiscTocReader(new DiscToc(1, [], 0)),
            _ => new AudioCdMetadataResolver(new FakeMusicBrainzLookup(), new FakeGnuDbLookup(),
                new FakeCoverArtLookup(), new AudioCdCoverRenderer()));

        var capture = await GatherAsync(plugin,
            ScannedDisc(), CancellationToken.None);

        Assert.Null(capture);
    }

    [Fact]
    public async Task Cancellation_IsPropagated()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var mb = new FakeMusicBrainzLookup((_, token) =>
        {
            token.ThrowIfCancellationRequested();
            return Task.FromResult<DiscMetadata?>(null);
        });
        var plugin = CreatePlugin(new FakeDiscTocReader(AudioCdFixtures.ExampleToc()),
            _ => new AudioCdMetadataResolver(mb, new FakeGnuDbLookup(), new FakeCoverArtLookup(),
                new AudioCdCoverRenderer()));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => GatherAsync(plugin,
            ScannedDisc(), cancelled.Token));
    }

    [Fact]
    public void PluginProject_ShipsNoDiscoveryManifest()
    {
        var projectDirectory = FindPluginProjectDirectory();

        Assert.False(File.Exists(Path.Combine(projectDirectory, "plugin.json")));
        Assert.Empty(Directory.EnumerateFiles(projectDirectory, "plugin.json", SearchOption.AllDirectories));
    }

    private static async Task<CapturedDisc?> CaptureAsync(AudioCdSettings settings, DiscMetadata? mb = null,
        DiscMetadata? gnu = null, DiscMetadata? metadata = null, FakeMusicBrainzLookup? musicBrainz = null,
        FakeGnuDbLookup? gnuDb = null, FakeCoverArtLookup? cover = null, MetadataGatheringInput? root = null)
    {
        var musicBrainzLookup = musicBrainz ?? new FakeMusicBrainzLookup(mb ?? metadata);
        var gnudbLookup = gnuDb ?? new FakeGnuDbLookup(gnu ?? metadata);
        var plugin = CreatePlugin(new FakeDiscTocReader(AudioCdFixtures.ExampleToc()),
            _ => new AudioCdMetadataResolver(musicBrainzLookup, gnudbLookup,
                cover ?? new FakeCoverArtLookup(AudioCdFixtures.CoverPng(300)), new AudioCdCoverRenderer()), settings);

        return await GatherAsync(plugin,
            root ?? ScannedDisc(), CancellationToken.None);
    }

    private static MetadataGatheringInput ScannedDisc() => new() { Path = Path.GetFullPath("fixture-device") };

    private static AudioCdMetadataPlugin CreatePlugin(FakeDiscTocReader reader,
        Func<AudioCdSettings, AudioCdMetadataResolver> factory, AudioCdSettings? settings = null) =>
        new(reader, factory, () => settings ?? AudioCdSettings.Default);

    private static async Task<CapturedDisc?> GatherAsync(AudioCdMetadataPlugin plugin, MetadataGatheringInput root,
        CancellationToken token)
    {
        var queue = new TrackQueue();
        using var input = new MetadataGatheringInput { Path = root.Path, IndexQueue = queue };
        var properties = new Dictionary<string, object>();
        var result = await plugin.GatherAsync(MetadataTarget.Text(root.Path ?? string.Empty), properties, input, token);
        return result.Skipped ? null : new CapturedDisc(plugin.SourceId, properties, queue.Items);
    }

    private sealed record CapturedDisc(string SchemaId, IReadOnlyDictionary<string, object> Properties, IReadOnlyList<IndexWorkItem> Parts);

    private sealed class TrackQueue : IIndexWorkItemQueue
    {
        public List<IndexWorkItem> Items { get; } = [];

        public void Enqueue(IndexWorkItemSet items) => Items.AddRange(items.Items);
    }

    private static object? Find(IReadOnlyDictionary<string, object> values, string key) =>
        values.GetValueOrDefault(key);

    private static string? Text(IReadOnlyDictionary<string, object> values, string key) => Find(values, key) as string;

    private static long Integer(IReadOnlyDictionary<string, object> values, string key) => Convert.ToInt64(values[key]);

    private static double Number(IReadOnlyDictionary<string, object> values, string key) =>
        Assert.IsType<double>(values[key]);

    private static byte[]? Cover(IReadOnlyDictionary<string, object> values) =>
        Find(values, KnownPropertyKeys.CoverImage) as byte[];

    private static int LongestEdge(byte[] png)
    {
        using var decoded = SKBitmap.Decode(png);
        return Math.Max(decoded!.Width, decoded.Height);
    }

    private static string FindPluginProjectDirectory()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "src", "SkyCD.Plugin.Metadata.Audio");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate the audio plugin project directory.");
    }

    private sealed class HttpRequestExceptionLike : Exception
    {
    }
}
