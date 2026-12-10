using SkyCD.SDK.Capabilities.Properties;
using System;
using System.Collections.Generic;
using System.Buffers.Binary;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.SDK.Capabilities.Media;
using SkyCD.Plugin.Metadata.Audio.Exceptions;
using SkyCD.Plugin.Metadata.Audio.Models;

namespace SkyCD.Plugin.Metadata.Audio.Parsing;

/// <summary>
/// Identifies the container from its bytes and hands the source to the TagLibSharp-backed reader.
/// </summary>
/// <remarks>
/// Detection is content-first: the host selects this plugin by extension or MIME type, but a file catalogued
/// with the wrong extension is still read correctly, and one whose bytes match nothing this plugin supports
/// fails with a clear reason rather than being half-parsed by the wrong reader.
/// </remarks>
internal static class AudioProber
{
    public static Task<AudioProbe> ProbeAsync(
        MetadataGatheringInput input,
        IDictionary<string, object> properties,
        AudioPluginOptions options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);
        cancellationToken.ThrowIfCancellationRequested();

        return ProbeCoreAsync(input, properties, cancellationToken);
    }

    private static async Task<AudioProbe> ProbeCoreAsync(
        MetadataGatheringInput input,
        IDictionary<string, object> properties,
        CancellationToken cancellationToken)
    {
        var reader = new AudioSourceReader(input);
        var header = await reader.ReadAsync(0, 36, cancellationToken).ConfigureAwait(false);
        var container = DetectContainer(header.Span, System.IO.Path.GetExtension(input.FileName) ?? string.Empty);
        if (header.Length >= 10 && StartsWith(header.Span, 0, "ID3"u8))
        {
            // ID3 can precede raw AAC and FLAC as well as MPEG audio.
            var bytes = header.Span;
            var size = (bytes[6] << 21) | (bytes[7] << 14) | (bytes[8] << 7) | bytes[9];
            var footerSize = bytes[3] == 4 && (bytes[5] & 0x10) != 0 ? 10 : 0;
            var afterTag = await reader.ReadAsync(10L + size + footerSize, 36, cancellationToken).ConfigureAwait(false);
            container = DetectContainer(afterTag.Span, string.Empty) switch
            {
                "" => container,
                var detected => detected
            };
        }

        if (container.Length == 0)
        {
            container = FromContentType(properties.TryGetValue(KnownPropertyKeys.MimeType, out var value) ? value as string : null);
        }
        if (container.Length == 0)
        {
            throw new AudioDecodeException("the bytes match no supported audio container");
        }

        return container switch
        {
            "mp3" or "flac" or "ogg" or "mp4" or "wv" or "ape" =>
                await TagLibAudioProber.ProbeAsync(reader, container, cancellationToken).ConfigureAwait(false),
            "au" or "voc" => await LegacyAudioProber.ProbeAsync(reader, container, cancellationToken).ConfigureAwait(false),
            _ => AtlAudioProber.Probe(reader, container, cancellationToken)
        };
    }

    internal static string DetectContainer(ReadOnlySpan<byte> header, string extension)
    {
        if (StartsWith(header, 0, "fLaC"u8))
        {
            return "flac";
        }

        if (StartsWith(header, 0, "OggS"u8))
        {
            return header.Length > 26 && StartsWith(header, 27 + header[26], "OpusHead"u8) ? "opus" : "ogg";
        }

        // An MP4 file type box starts at offset 4, after the box size.
        if (header.Length >= 8 && StartsWith(header, 4, "ftyp"u8))
        {
            return "mp4";
        }

        if (StartsWith(header, 0, "ID3"u8))
        {
            return FromExtension(extension) is "aac" or "mp2" ? FromExtension(extension) : "mp3";
        }

        if (StartsWith(header, 0, "RIFF"u8) || StartsWith(header, 0, "RF64"u8))
        {
            return StartsWith(header, 8, "WAVE"u8) ? "wav" : string.Empty;
        }

        if (StartsWith(header, 0, "FORM"u8))
        {
            return StartsWith(header, 8, "AIFF"u8) || StartsWith(header, 8, "AIFC"u8) ? "aiff" : string.Empty;
        }

        if (StartsWith(header, 0, [0x30, 0x26, 0xB2, 0x75, 0x8E, 0x66, 0xCF, 0x11,
                0xA6, 0xD9, 0x00, 0xAA, 0x00, 0x62, 0xCE, 0x6C])) return "wma";
        if (StartsWith(header, 0, "wvpk"u8)) return "wv";
        if (StartsWith(header, 0, "MAC "u8)) return "ape";
        if (StartsWith(header, 0, "caff"u8)) return "caf";
        if (StartsWith(header, 0, ".snd"u8)) return "au";
        if (StartsWith(header, 0, "Creative Voice File\u001a"u8)) return "voc";
        if (StartsWith(header, 0, "ADIF"u8)) return "aac";
        if (StartsWith(header, 0, [0x0B, 0x77])) return "ac3";
        if (header.Length >= 4 && BinaryPrimitives.ReadUInt32BigEndian(header) is
                0x7FFE8001 or 0xFE7F0180 or 0x1FFFE800 or 0xFF1F00E8) return "dts";

        // Both ADTS and MPEG audio begin with sync bits. ADTS has zero in the layer bits.
        if (header.Length >= 4 && header[0] == 0xFF && (header[1] & 0xE0) == 0xE0)
        {
            return (header[1] & 0x06) switch
            {
                0 when (header[1] & 0xF0) == 0xF0 => "aac",
                2 when (header[1] & 0x18) != 0x08 => "mp3",
                4 when (header[1] & 0x18) != 0x08 => "mp2",
                6 when (header[1] & 0x18) != 0x08 => "mp1",
                _ => FromExtension(extension)
            };
        }

        return FromExtension(extension);
    }

    private static bool StartsWith(ReadOnlySpan<byte> data, int offset, ReadOnlySpan<byte> marker) =>
        offset < data.Length && data[offset..].StartsWith(marker);

    private static string FromExtension(string extension) =>
        (extension ?? string.Empty).ToLowerInvariant() switch
        {
            ".mp3" => "mp3",
            ".flac" => "flac",
            ".ogg" or ".oga" => "ogg",
            ".opus" => "opus",
            ".m4a" or ".m4b" or ".alac" => "mp4",
            ".wav" or ".wave" or ".bwf" or ".bwav" => "wav",
            ".aif" or ".aiff" or ".aifc" => "aiff",
            ".aac" or ".adts" => "aac",
            ".au" or ".snd" => "au",
            ".mp1" => "mp1",
            ".mp2" => "mp2",
            ".wma" => "wma",
            ".ac3" => "ac3",
            ".dts" => "dts",
            ".wv" => "wv",
            ".ape" => "ape",
            ".voc" => "voc",
            ".caf" => "caf",
            _ => string.Empty
        };

    private static string FromContentType(string? contentType) => contentType?.ToLowerInvariant() switch
    {
        "audio/mpeg" or "audio/mp3" => "mp3",
        "audio/flac" or "audio/x-flac" => "flac",
        "audio/ogg" or "application/ogg" => "ogg",
        "audio/opus" => "opus",
        "audio/mp4" or "audio/x-m4a" => "mp4",
        "audio/wav" or "audio/wave" or "audio/x-wav" or "audio/vnd.wave" => "wav",
        "audio/aiff" or "audio/x-aiff" => "aiff",
        "audio/aac" or "audio/aacp" or "audio/x-aac" => "aac",
        "audio/x-ms-wma" => "wma",
        "audio/ac3" => "ac3",
        "audio/vnd.dts" => "dts",
        "audio/wavpack" or "audio/x-wavpack" => "wv",
        "audio/ape" or "audio/x-ape" => "ape",
        "audio/basic" or "audio/x-au" => "au",
        "audio/x-voc" => "voc",
        "audio/x-caf" => "caf",
        _ => string.Empty
    };
}
