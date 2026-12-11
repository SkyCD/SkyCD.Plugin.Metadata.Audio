namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioInvalidVocParametersException()
    : AudioDecodeException("the voc source has invalid sample rate or channels");
