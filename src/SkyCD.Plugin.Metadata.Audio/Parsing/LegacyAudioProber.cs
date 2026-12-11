using System;
using System.Buffers.Binary;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Metadata.Audio.Exceptions;

namespace SkyCD.Plugin.Metadata.Audio.Parsing;

internal static class LegacyAudioProber
{
    public static async Task<AudioProbe> ProbeAsync(
        AudioSourceReader reader, string container, CancellationToken cancellationToken)
    {
        if (container == "au")
        {
            var header = await reader.ReadAsync(0, 24, cancellationToken).ConfigureAwait(false);
            return ReadAu(header.Span, reader.Length);
        }

        var vocHeader = await reader.ReadAsync(0, 26, cancellationToken).ConfigureAwait(false);
        if (vocHeader.Length < 26 || !vocHeader.Span.StartsWith("Creative Voice File\u001a"u8))
        {
            throw new AudioInvalidHeaderException("voc");
        }

        long offset = BinaryPrimitives.ReadUInt16LittleEndian(vocHeader.Span[20..]);
        var version = BinaryPrimitives.ReadUInt16LittleEndian(vocHeader.Span[22..]);
        var checksum = BinaryPrimitives.ReadUInt16LittleEndian(vocHeader.Span[24..]);
        if (offset < 26 || checksum != unchecked((ushort)(0x1233 - version)))
        {
            throw new AudioInvalidVocHeaderFieldsException();
        }

        int? extendedRate = null;
        int? extendedEncoding = null;
        var channels = 1;
        while (offset < reader.Length)
        {
            var block = await reader.ReadAsync(offset, 4, cancellationToken).ConfigureAwait(false);
            if (block.Length < 4 || block.Span[0] == 0)
            {
                break;
            }

            var size = block.Span[1] | (block.Span[2] << 8) | (block.Span[3] << 16);
            var dataOffset = offset + 4;
            if (size > reader.Length - dataOffset)
            {
                throw new AudioTruncatedVocBlockException();
            }

            switch (block.Span[0])
            {
                case 8 when size >= 4:
                    var extended = await ReadVocBlockAsync(reader, dataOffset, 4, cancellationToken).ConfigureAwait(false);
                    channels = extended.Span[3] + 1;
                    extendedRate = 256_000_000 /
                        ((65536 - BinaryPrimitives.ReadUInt16LittleEndian(extended.Span)) * channels);
                    extendedEncoding = extended.Span[2];
                    break;
                case 1 when size > 2:
                    var sound = await ReadVocBlockAsync(reader, dataOffset, 2, cancellationToken).ConfigureAwait(false);
                    return CreateVoc(extendedRate ?? 1_000_000 / (256 - sound.Span[0]), channels,
                        extendedEncoding ?? sound.Span[1], null);
                case 9 when size > 12:
                    var info = await ReadVocBlockAsync(reader, dataOffset, 12, cancellationToken).ConfigureAwait(false);
                    var rate = BinaryPrimitives.ReadInt32LittleEndian(info.Span);
                    var encoding = BinaryPrimitives.ReadUInt16LittleEndian(info.Span[6..]);
                    return CreateVoc(rate, info.Span[5], encoding, info.Span[4]);
            }

            offset = dataOffset + size;
        }

        throw new AudioMissingVocBlockException();
    }

    private static async Task<ReadOnlyMemory<byte>> ReadVocBlockAsync(
        AudioSourceReader reader, long offset, int size, CancellationToken cancellationToken)
    {
        var header = await reader.ReadAsync(offset, size, cancellationToken).ConfigureAwait(false);
        return header.Length == size ? header : throw new AudioTruncatedVocBlockException();
    }

    private static AudioProbe ReadAu(ReadOnlySpan<byte> header, long length)
    {
        if (header.Length < 24 || !header.StartsWith(".snd"u8))
        {
            throw new AudioInvalidHeaderException("au");
        }

        var offset = BinaryPrimitives.ReadUInt32BigEndian(header[4..]);
        var size = BinaryPrimitives.ReadUInt32BigEndian(header[8..]);
        var encoding = BinaryPrimitives.ReadUInt32BigEndian(header[12..]);
        var rate = BinaryPrimitives.ReadInt32BigEndian(header[16..]);
        var channels = BinaryPrimitives.ReadInt32BigEndian(header[20..]);
        var dataLength = size == uint.MaxValue ? length - offset : size;
        if (offset < 24 || dataLength <= 0 || dataLength > length - offset || rate <= 0 || channels <= 0)
        {
            throw new AudioInvalidAuParametersException();
        }

        var (codec, bits) = encoding switch
        {
            1 => ("pcm_mulaw", 8),
            2 => ("pcm_s8", 8),
            3 => ("pcm_s16be", 16),
            4 => ("pcm_s24be", 24),
            5 => ("pcm_s32be", 32),
            6 => ("pcm_f32be", 32),
            7 => ("pcm_f64be", 64),
            27 => ("pcm_alaw", 8),
            _ => ((string?)null, 0)
        };
        var bitRate = (double)rate * channels * bits;
        return new AudioProbe
        {
            Container = "au",
            Codec = codec,
            SampleRateHz = rate,
            Channels = channels,
            BitDepth = bits > 0 ? bits : null,
            BitrateKbps = bitRate is >= 1000 and <= (double)int.MaxValue * 1000 ? (int)(bitRate / 1000) : null,
            DurationSeconds = bitRate > 0 ? dataLength * 8 / bitRate : null
        };
    }

    private static AudioProbe CreateVoc(int rate, int channels, int encoding, int? bits)
    {
        if (rate <= 0 || channels <= 0)
        {
            throw new AudioInvalidVocParametersException();
        }

        return new AudioProbe
        {
            Container = "voc",
            Codec = encoding switch
            {
                0 => "pcm_u8",
                1 or 2 or 3 => "adpcm_sbpro",
                4 => "pcm_s16le",
                6 => "pcm_alaw",
                7 => "pcm_mulaw",
                0x200 => "adpcm_ct",
                _ => null
            },
            SampleRateHz = rate,
            Channels = channels,
            BitDepth = bits is > 0 ? bits : encoding is 0 or 6 or 7 ? 8 : null
        };
    }
}
