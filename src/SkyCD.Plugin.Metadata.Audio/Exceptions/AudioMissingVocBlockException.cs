namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioMissingVocBlockException()
    : AudioDecodeException("the voc source has no readable audio block");
