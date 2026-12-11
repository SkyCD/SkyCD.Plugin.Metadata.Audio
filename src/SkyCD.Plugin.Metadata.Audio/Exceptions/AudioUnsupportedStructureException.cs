using System;

namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioUnsupportedStructureException(string container, Exception innerException)
    : AudioDecodeException($"the {container} structure is not supported", innerException);
