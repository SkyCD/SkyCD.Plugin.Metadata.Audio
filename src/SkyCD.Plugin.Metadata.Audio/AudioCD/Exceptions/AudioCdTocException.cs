using System;

namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Exceptions;

/// <summary>
/// Exception thrown when the table of contents of an audio CD cannot be read from the drive.
/// </summary>
public abstract class AudioCdTocException : Exception
{
    private const string PredefinedMessage = "The audio CD table of contents could not be read.";

    protected AudioCdTocException()
        : base(PredefinedMessage)
    {
    }

    protected AudioCdTocException(string details)
        : base($"{PredefinedMessage} Details: {details}")
    {
    }

    protected AudioCdTocException(string details, Exception innerException)
        : base($"{PredefinedMessage} Details: {details}", innerException)
    {
    }
}
