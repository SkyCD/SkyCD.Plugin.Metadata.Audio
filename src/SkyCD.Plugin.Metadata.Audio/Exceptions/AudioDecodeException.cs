using System;

namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

/// <summary>
/// Exception thrown when a source claims an audio extension or MIME type but its container cannot be read.
/// </summary>
public abstract class AudioDecodeException : Exception
{
    private const string PredefinedMessage = "The audio source could not be read.";

    protected AudioDecodeException()
        : base(PredefinedMessage)
    {
    }

    protected AudioDecodeException(string details)
        : base($"{PredefinedMessage} Details: {details}")
    {
    }

    protected AudioDecodeException(string details, Exception innerException)
        : base($"{PredefinedMessage} Details: {details}", innerException)
    {
    }
}
