# Audio Tags, Cover Art and Audio CDs for SkyCD

Read audio tags and embedded cover art, and identify audio CD tracks. Optional disc lookups use [MusicBrainz](https://musicbrainz.org/) and [GnuDb](https://gnudb.org/).

## Install and use

In SkyCD 3, open **Options → Plugins → Browse**, search for **Audio Tags, Cover Art and Audio CDs**, and install it. Restart SkyCD, then scan your collection.

## Supported formats

[MP3](https://www.iis.fraunhofer.de/en/ff/amm/consumer-electronics/mp3.html), [FLAC](https://xiph.org/flac/format.html), [Ogg Vorbis](https://xiph.org/vorbis/), [M4A](https://www.loc.gov/preservation/digital/formats/fdd/fdd000234.shtml), [Audio CD](https://en.wikipedia.org/wiki/Compact_Disc_Digital_Audio).

## Run the tests

With the .NET 10 SDK and read access to the SkyCD GitHub Packages NuGet source, run the following command.

    dotnet test tests/SkyCD.Plugin.Metadata.Audio.Tests/SkyCD.Plugin.Metadata.Audio.Tests.csproj -c Release

## License

[MIT](LICENSE). See the [original SkyCD notice](NOTICE-SkyCD-BSD-2-Clause.txt) for extracted code.

The bundled `TagLibSharp.dll` dependency is licensed under LGPL-2.1-only. Its notice and license are in [third-party/TagLibSharp](third-party/TagLibSharp).
