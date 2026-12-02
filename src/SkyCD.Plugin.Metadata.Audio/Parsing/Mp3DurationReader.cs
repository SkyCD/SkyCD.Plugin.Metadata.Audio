using System;
using System.Buffers.Binary;
using System.Threading;
using System.Threading.Tasks;
using TagLib.Mpeg;

namespace SkyCD.Plugin.Metadata.Audio.Parsing;

internal static class Mp3DurationReader
{
    private const int FrameCountFlag = 1;
    private const int ByteCountFlag = 2;
    private const int SeekTableFlag = 4;
    private const int QualityFlag = 8;
    private const int SeekTableBytes = 100;
    private const int EncoderDelayOffset = 21;
    private const int EncoderDelayBytes = 3;
    private const int MaximumPrefixBytes = 36 + 8 + 4 + 4 + SeekTableBytes + 4 + EncoderDelayOffset + EncoderDelayBytes;

    // TagLib's bitrate may be the stream average. Use the first frame's bitrate index to bound the header.
    private static ReadOnlySpan<int> Mpeg1Bitrates => [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320, 0];
    private static ReadOnlySpan<int> Mpeg2Bitrates => [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160, 0];

    public static async Task<double?> ReadAsync(AudioSourceReader reader, long offset, AudioHeader header,
        CancellationToken cancellationToken)
    {
        var prefix = await reader.ReadAsync(offset, MaximumPrefixBytes, cancellationToken).ConfigureAwait(false);
        return ReadDuration(prefix.Span, header);
    }

    private static double? ReadDuration(ReadOnlySpan<byte> prefix, AudioHeader header)
    {
        if (prefix.Length < 4 || prefix[0] != 0xff || (prefix[1] & 0xe6) != 0xe2)
        {
            return null;
        }

        var mpeg1 = header.Version == TagLib.Mpeg.Version.Version1;
        var bitrate = (mpeg1 ? Mpeg1Bitrates : Mpeg2Bitrates)[prefix[2] >> 4];
        var frameBytes = (mpeg1 ? 144000 : 72000) * bitrate / header.AudioSampleRate + ((prefix[2] >> 1) & 1);
        var offset = XingHeader.XingHeaderOffset(header.Version, header.ChannelMode);
        var available = Math.Min(prefix.Length, frameBytes) - offset;
        if (available < 12)
        {
            return null;
        }

        var tag = prefix.Slice(offset, available);
        if (!tag.StartsWith("Xing"u8) && !tag.StartsWith("Info"u8))
        {
            return null;
        }

        var fields = BinaryPrimitives.ReadUInt32BigEndian(tag[4..]);
        var frames = BinaryPrimitives.ReadUInt32BigEndian(tag[8..]);
        if ((fields & FrameCountFlag) == 0 || frames == 0)
        {
            return null;
        }

        var samples = frames * (mpeg1 ? 1152L : 576L);
        var encoderOffset = 12 + ((fields & ByteCountFlag) != 0 ? 4 : 0)
            + ((fields & SeekTableFlag) != 0 ? SeekTableBytes : 0) + ((fields & QualityFlag) != 0 ? 4 : 0);
        if (tag.Length >= encoderOffset + EncoderDelayOffset + EncoderDelayBytes)
        {
            var encoder = tag[encoderOffset..];
            if (encoder.StartsWith("LAME"u8) || encoder.StartsWith("Lavf"u8) || encoder.StartsWith("Lavc"u8))
            {
                // The encoder extension packs delay and end padding as two 12-bit sample counts.
                var delay = (encoder[EncoderDelayOffset] << 4) | (encoder[EncoderDelayOffset + 1] >> 4);
                var padding = ((encoder[EncoderDelayOffset + 1] & 0xf) << 8) | encoder[EncoderDelayOffset + 2];
                if (delay + padding < samples)
                {
                    samples -= delay + padding;
                }
            }
        }

        return (double)samples / header.AudioSampleRate;
    }
}
