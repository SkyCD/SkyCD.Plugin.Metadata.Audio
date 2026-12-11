namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Exceptions;

public sealed class AudioCdDiscIdTocLimitException()
    : AudioCdTocException("The table of contents is outside the range both disc id schemes support.");
