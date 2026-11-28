# Audio Tags, Cover Art and Audio CDs for SkyCD

Read audio tags and embedded cover art, and identify audio CD tracks. Optional disc lookups use [MusicBrainz](https://musicbrainz.org/) and [GnuDb](https://gnudb.org/).

## Install and use

In SkyCD 3, open **Options → Plugins → Browse**, search for **Audio Tags, Cover Art and Audio CDs**, and install it. Restart SkyCD, then scan your collection.

## Supported formats

| Format | File extensions |
| --- | --- |
| MPEG audio | `.mp1`, `.mp2`, `.mp3` |
| Raw AAC | `.aac`, `.adts` |
| AAC and Apple Lossless in MP4 audio | `.m4a`, `.m4b`, `.alac` |
| FLAC | `.flac` |
| Ogg Vorbis and Ogg Opus | `.ogg`, `.oga`, `.opus` |
| WAV and Broadcast WAV | `.wav`, `.wave`, `.bwf`, `.bwav` |
| AIFF and AIFF-C | `.aif`, `.aiff`, `.aifc` |
| Windows Media Audio | `.wma` |
| Dolby Digital and DTS | `.ac3`, `.dts` |
| WavPack and Monkey's Audio | `.wv`, `.ape` |
| Core Audio Format | `.caf` |
| Creative Voice and Sun/NeXT audio | `.voc`, `.au` |

The plugin reads tags, technical fields and embedded artwork when the format and file provide them.
Broadcast WAV is read as WAV, with the same catalog fields. AU and VOC supply technical fields from
their headers. VOC reports the format of its first audio block.

Audio CDs are identified separately during catalog scanning. An `.mp4` file is eligible for this
plugin when catalogued with the `audio/mp4` media type.

## Run the tests

With the .NET 10 SDK and read access to the SkyCD GitHub Packages NuGet source, run the following command.

    dotnet test tests/SkyCD.Plugin.Metadata.Audio.Tests/SkyCD.Plugin.Metadata.Audio.Tests.csproj -c Release

## License

[MIT](LICENSE).

The bundled `TagLibSharp.dll` dependency is licensed under LGPL-2.1-only. Its notice and license are in [third-party/TagLibSharp](third-party/TagLibSharp).

Additional formats use [ATL for .NET](https://github.com/Zeugma440/atldotnet), licensed under MIT.
