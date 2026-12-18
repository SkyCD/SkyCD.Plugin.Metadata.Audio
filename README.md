[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Metadata.Audio?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Metadata.Audio?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Audio/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Metadata.Audio/nuget.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Audio/actions/workflows/nuget.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Metadata.Audio/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Audio/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# Audio Tags, Cover Art and Audio CDs

When SkyCD scans your music, this plugin reads the information already written inside each
audio file (title, artist, album, track number, year, genre) along with the technical
details such as format, bitrate, length and sample rate, and it brings out any album cover
embedded in the file. If you catalog an audio CD, it works out which disc and which tracks
you have by looking them up online, so the album and track details are filled in for you.
Your music files are only ever read, never changed.

![The Audio CD page in SkyCD Options, with online sources, disc record, track record and network settings](.github/images/SkyCD.Plugin.Metadata.Audio-options.png)

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "Audio Tags, Cover Art and Audio CDs" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download the latest `SkyCD.Plugin.Metadata.Audio.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Audio/releases).
2. Rename it to `.zip`, extract it, and copy the plugin files into a new folder under your
   SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

## Quick start

1. Install the plugin and scan a folder of music, for example `D:\Music\Jazz\Kind of Blue`.
2. SkyCD reads every audio file it finds. Each entry gains its **Title**, **Artist**,
   **Album**, **Album artist**, **Genre**, **Track number** and **Year** from the file's own
   tags, plus **Duration**, **Bitrate**, **Sample rate**, **Channels** and **Bit depth** from
   the audio stream. An MP3 of *So What* comes out as *So What* by *Miles Davis*, album
   *Kind of Blue*, track 1, about 9:22 long, 192 kbit/s, 44.1 kHz stereo.
3. Files that carry a picture (a FLAC with embedded cover art, an `.m4a` with artwork) show
   that album cover as a thumbnail in the catalog. Embedded art larger than 4 MiB is still
   reported as present but is not attached.
4. To catalogue an audio CD, insert it and add the disc (or the drive) as a catalog root. The
   plugin reads the disc's table of contents, looks the disc up on MusicBrainz and then GnuDb,
   and adds one record for the disc (album, artist, year, genre, country, label and track
   count) plus a record per track named `Track 01.cda`, `Track 02.cda`, … with title, artist,
   album, track number and length.

Reading tags and cover art is entirely local: no file ever leaves your machine. Only the
audio CD lookup contacts MusicBrainz or GnuDb, and a disc that is not found is simply
skipped, so the scan continues.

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
| Creative Voice and Sun/NeXT audio | `.voc`, `.au`, `.snd` |

The plugin also claims the matching `audio/*` types, so a file with an unfamiliar extension is
still picked up when it is catalogued with an audio media type. An `.mp4` file belongs to the
video plugin, so an M4A needs an audio extension or the `audio/mp4` media type. A field the
file does not carry is left out rather than stored as empty or zero, which keeps "unknown"
distinguishable from "none" in search.

## Configuration

The plugin adds one page, **Options → Metadata → Audio CD**:

| Setting | What it does | Default |
| --- | --- | --- |
| MusicBrainz | Lets SkyCD identify a disc through MusicBrainz. | on |
| GnuDb | Lets SkyCD identify a disc through GnuDb, used when MusicBrainz has no match. | on |
| Work offline (never contact the sources) | Stops all lookups; a disc is left unidentified. | off |
| Write the artist name as a tag (disc record) | Adds the artist and album artist to the disc record. | on |
| Download the cover image (disc record) | Stores the album cover on the disc record. | on |
| Cover size (px) (disc record) | Longest edge of the disc cover, 32-2048. | 250 |
| Write the artist name as a tag (track record) | Adds the artist to each track record. | on |
| Download the cover image (track record) | Stores the cover on each track record. | on |
| Cover size (px) (track record) | Longest edge of the track cover, 32-2048. | 250 |
| Request timeout (seconds) | How long to wait for each online request, 1-30. | 8 |

MusicBrainz allows one request per second and GnuDb is a free community database, so missing
artwork and unmatched discs are skipped instead of retried. Turning off both sources, or
turning on **Work offline**, keeps the whole disc lookup local.

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Metadata.Audio/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK (see `global.json`). The plugin builds from the published
  `SkyCD.SDK` and `SkyCD.UI.Components` packages, so no SkyCD checkout is needed; restore
  requires access to the [SkyCD GitHub Packages feed](https://github.com/SkyCD?tab=packages)
  configured in `NuGet.Config`. Pin versions live in `Directory.Build.props`
  (`SkyCdSdkVersion`) and in the project files; keep them aligned with SkyCD `main`.
- Build and test: `dotnet restore` then `dotnet build src/SkyCD.Plugin.Metadata.Audio/SkyCD.Plugin.Metadata.Audio.csproj -c Release`
  and `dotnet test tests/SkyCD.Plugin.Metadata.Audio.Tests/SkyCD.Plugin.Metadata.Audio.Tests.csproj -c Release --no-build`
  (and the same for `SkyCD.Plugin.Metadata.Audio.Ui.Tests`). The repository has no solution
  file.

## License

The bundled `TagLibSharp.dll` dependency is licensed under LGPL-2.1-only. Its notice and license are in [third-party-licenses/TagLibSharp](third-party-licenses/TagLibSharp); `Ude.NetStandard`, a transitive TagLibSharp dependency, is MPL-1.1 and its notice is in [third-party-licenses/Ude.NetStandard](third-party-licenses/Ude.NetStandard).

Additional formats use [ATL for .NET](https://github.com/Zeugma440/atldotnet), licensed under MIT.