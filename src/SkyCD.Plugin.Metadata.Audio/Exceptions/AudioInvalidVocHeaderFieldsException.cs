namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioInvalidVocHeaderFieldsException()
    : AudioDecodeException("the voc header offset or checksum is invalid");
