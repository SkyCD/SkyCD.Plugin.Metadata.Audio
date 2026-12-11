namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioInvalidAuParametersException()
    : AudioDecodeException("the au source has invalid audio parameters");
