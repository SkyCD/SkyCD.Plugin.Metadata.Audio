namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioStreamReadException(string container)
    : AudioDecodeException($"the {container} stream could not be read");
