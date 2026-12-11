namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Exceptions;

public sealed class AudioCdFreedbDurationLimitException()
    : AudioCdTocException("The playing time is outside the range the freedb id can encode.");
