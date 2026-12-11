namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioInvalidHeaderException(string container)
    : AudioDecodeException($"the {container} header is invalid");
