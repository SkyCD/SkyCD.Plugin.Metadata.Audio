namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioTruncatedVocBlockException()
    : AudioDecodeException("the voc audio block is truncated");
