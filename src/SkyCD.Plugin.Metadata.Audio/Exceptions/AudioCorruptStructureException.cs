using System;

namespace SkyCD.Plugin.Metadata.Audio.Exceptions;

public sealed class AudioCorruptStructureException(string container, Exception innerException)
    : AudioDecodeException($"the {container} structure is corrupt", innerException);
