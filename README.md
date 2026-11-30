<!--
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 08:15:20.362348
+ Revised: 	2026/11/30 16:52:57.980488
-->

<div align="center">

# jellyfin-plugin-reader

### A reading API for Jellyfin: series in order, the next item, comic pages and progress

A [Jellyfin](https://jellyfin.org) 10.11 server plugin for e-reader apps such as
[KOReader](https://koreader.rocks) (with
[koreader-jellyfin-reader](https://github.com/Ran-n/koreader-jellyfin-reader)). It gives your book
libraries what reading needs and Jellyfin lacks: series in reading order, "what comes next",
comic pages one by one, and reading progress.

[![Download jellyfin-plugin-reader](https://img.shields.io/badge/Download-jellyfin--plugin--reader-6b4fbb?style=for-the-badge)](https://github.com/Ran-n/jellyfin-plugin-reader/releases/latest)

[![Jellyfin 10.11](https://img.shields.io/badge/Jellyfin-10.11-00a4dc?style=flat-square)](https://jellyfin.org)
[![Status: early](https://img.shields.io/badge/status-early-orange?style=flat-square)](CHANGELOG.md)
[![License: PBL v2.0](https://img.shields.io/badge/license-PBL%20v2.0-blue?style=flat-square)](LICENSE)

[Why](#why) · [Install](#install) · [API](#api) · [Login](#login) · [Privacy](#privacy) ·
[Build and test](#build-and-test)

</div>

> [!NOTE]
> Early version, tested against a real Jellyfin 10.11.6 with books, comics and manga libraries.
> See the [changelog](CHANGELOG.md).

---

## Why

Jellyfin keeps books, comics and manga, but its API is built for video. Its OPDS plugin only lists
files: no series order, no next item, whole downloads only, and no reading progress. This plugin
adds a small JSON API under `/Reader` that a reader app can use for all of that, for every book
library a user can see.

- **Series in reading order** from the files' own metadata: volume, then number, then name
  (ComicInfo `Series`/`Volume`/`Number` for comics, Calibre `series`/`series_index` for EPUB).
- **Next item** for any book in a series, or "nothing yet" when you've caught up.
- **Page streaming** for CBZ: the page count, then each page image on its own.
- **Progress**: percent read and finished, kept in Jellyfin per user (finished = played).
- **Whole files** with range requests, for downloads.

---

## Install

1. Download `jellyfin-plugin-reader-<version>.zip` from the
   [latest release](https://github.com/Ran-n/jellyfin-plugin-reader/releases/latest).
2. Unpack it into a folder `Reader` inside Jellyfin's `plugins` folder (Windows:
   `C:\ProgramData\Jellyfin\Server\plugins\Reader`; Linux: `/var/lib/jellyfin/plugins/Reader`).
3. Restart Jellyfin. **Dashboard › Plugins** lists *Reader*.

---

## API

All paths are under `/Reader`. Answers are JSON with Jellyfin's PascalCase field names.

| Call | Answer |
| --- | --- |
| `GET Libraries` | The user's book libraries: `[{Id, Name}]` |
| `GET Libraries/{id}/Series` | Series and standalone books: `[{Name, IsSeries, Count, Unread, NextId, FirstId}]` |
| `GET Libraries/{id}/Items?series=<name>` | A series' items in reading order: `[Item]` |
| `GET Items/{id}` | One `Item` |
| `GET Items/{id}/Next` | The next `Item` in its series, or `204` when there's none yet |
| `GET Items/{id}/File` | The whole file (range requests allowed) |
| `GET Items/{id}/Pages` | `{Count}` for a CBZ; `409` for other formats |
| `GET Items/{id}/Pages/{n}` | Page `n` (from 0) as an image; `404` past the end |
| `POST Items/{id}/Progress` | Body `{"percent": 0-100, "finished": bool}`; answers the updated `Item` |

`Item` = `{Id, Name, Series, Volume, Number, Format, FileName, Size, Streamable, Played, Percent}`.
An unknown item, one the user can't see, or one whose file is gone answers `404`.

---

## Login

Every call needs one of:

- **HTTP Basic** with a Jellyfin user name and password: the login e-readers already keep for
  OPDS. Checked by Jellyfin (wrong passwords count towards its lock-out) and remembered for ten
  minutes as a hash, because a streamed comic sends one request per page.
- **A Jellyfin access token** (`X-Emby-Token` or `Authorization: MediaBrowser Token=...`). As in
  Jellyfin's own API, an API key or an administrator may add `?userId=<id>` to act for that user.

Without a valid login the answer is `401` with a Basic challenge.

---

## Privacy

The plugin adds no outside connections, stores nothing of its own and logs only failed logins
(user name and address). Over plain `http://` the login and the files cross the network
unencrypted, as for the rest of Jellyfin.

---

## Build and test

Needs the .NET 9 SDK.

```
dotnet test -c Release
dotnet build src/Jellyfin.Plugin.Reader -c Release
```

The plugin is `Jellyfin.Plugin.Reader.dll` plus `meta.json` in `src/Jellyfin.Plugin.Reader/bin/Release/net9.0/`
(keep `meta.json`'s `version` in step with `Directory.Build.props`). Warnings
are errors and the .NET analyzers run at the recommended level.

| Folder | What it holds |
| --- | --- |
| `src/Jellyfin.Plugin.Reader/Api` | The controller and login handling |
| `src/Jellyfin.Plugin.Reader/Library` | Jellyfin queries, reading order, progress |
| `src/Jellyfin.Plugin.Reader/Pages` | CBZ pages |
| `src/Jellyfin.Plugin.Reader/Model` | What the API sends and receives |
| `tests/Jellyfin.Plugin.Reader.Tests` | Unit tests (xUnit) |

## License

[PayBack License (PBL) v2.0](LICENSE). Ownership and revenue shares: [CONTRIBUTORS](CONTRIBUTORS).
