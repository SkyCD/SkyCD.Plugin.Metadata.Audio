namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioUnsupportedContainerException()
    : AudioDecodeException("the bytes match no supported audio container");
