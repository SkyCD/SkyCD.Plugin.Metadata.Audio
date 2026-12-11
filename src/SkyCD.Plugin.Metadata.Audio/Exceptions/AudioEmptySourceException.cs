namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioEmptySourceException()
    : AudioDecodeException("the source is empty");
