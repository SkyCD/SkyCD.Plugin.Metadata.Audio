using System;

namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioMalformedStructureException(string container, Exception innerException)
    : AudioDecodeException($"the {container} structure is malformed", innerException);
