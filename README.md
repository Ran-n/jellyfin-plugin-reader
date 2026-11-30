<!--
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 08:15:20.362348
+ Revised: 	2026/11/30 22:11:18.211606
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

[Why](#why) · [Install](#install) · [Updates](#updates) · [API](#api) · [Login](#login) · [Privacy](#privacy) ·
[Check a download](#check-a-download) · [Build and test](#build-and-test)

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
- **Updates itself.** Once a day it looks for a newer release; installing it is one button on its
  settings page, after the download's signature and checksum are checked.

---

## Install

1. Download `jellyfin-plugin-reader-<version>.zip` from the
   [latest release](https://github.com/Ran-n/jellyfin-plugin-reader/releases/latest).
2. Unpack it into a folder `Reader` inside Jellyfin's `plugins` folder (Windows:
   `C:\ProgramData\Jellyfin\Server\plugins\Reader`; Linux: `/var/lib/jellyfin/plugins/Reader`).
3. Restart Jellyfin. **Dashboard › Plugins** lists *Reader*.

Or through Jellyfin's catalogue: **Dashboard › Plugins › Repositories › +**, name `Reader`, URL
`https://raw.githubusercontent.com/Ran-n/jellyfin-plugin-reader/main/manifest.json`, then install
*Reader* from the catalogue (category Books) and restart Jellyfin.

---

## Updates

The plugin's settings page (**Dashboard › Plugins › Reader**) has two parts:

- **Updates**: the running version, the last check, **Check for updates automatically** (on), **Check
  now**, **Update to X**, **Skip this version** and **Stop skipping**. Once a day (the scheduled task
  *Check for Reader plugin updates*) the plugin asks GitHub and GitLab for the latest release. An update
  is installed only after its `.minisig` signature holds for that version, file name and checksum under
  the release key built into the plugin, and again for the downloaded bytes. It is put beside the running
  version and starts when Jellyfin restarts; the plugin never restarts Jellyfin itself.
- **About**: version, author, license and the project's addresses.

Installed from Jellyfin's catalogue instead, Jellyfin offers each new version itself (it checks only an
MD5 checksum); the plugin's own updater works either way.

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

The plugin's only outside connection is the update check: once a day (unless turned off) it asks
GitHub and GitLab for the latest release, sending only its name and version. It stores only its
settings (the check's on/off switch, the last check's time and a skipped version) and logs failed
logins (user name and address) and update checks. Over plain `http://` the login and the files cross the network
unencrypted, as for the rest of Jellyfin.

---

## Check a download

Every release file has a `.b3` (BLAKE3) and a `.minisig` beside it. Check one by hand with
[minisign](https://jedisct1.github.io/minisign/):

```
minisign -Vm jellyfin-plugin-reader-<version>.zip -P RWReJgxkOaTGYgTsFMlw206cmE4oSFK36chiwuOb9q7CQHGbBRb2AXVo
```

That key signs every release. If it is ever lost, releases are signed with the backup key
`RWSY0qkVCtAxyVNBbNsbE/agutEf5jQDumwFeuaraDLoCFteYJhNY4IU`, which the plugin trusts too.

---

## Build and test

Needs the .NET 9 SDK.

```
dotnet test -c Release
dotnet build src/Jellyfin.Plugin.Reader -c Release
```

The plugin is `Jellyfin.Plugin.Reader.dll`, `BouncyCastle.Cryptography.dll` and `meta.json` in
`src/Jellyfin.Plugin.Reader/bin/Release/net9.0/` (keep `meta.json`'s `version` in step with
`Directory.Build.props`). Warnings are errors and the .NET analyzers run at the recommended level.
Releases: see [CONTRIBUTING](CONTRIBUTING.md#releases).

| Folder | What it holds |
| --- | --- |
| `src/Jellyfin.Plugin.Reader/Api` | The controller and login handling |
| `src/Jellyfin.Plugin.Reader/Library` | Jellyfin queries, reading order, progress |
| `src/Jellyfin.Plugin.Reader/Pages` | CBZ pages |
| `src/Jellyfin.Plugin.Reader/Model` | What the API sends and receives |
| `src/Jellyfin.Plugin.Reader/Update` | The updater: release check, HTTPS, verified download, install, its state and scheduled task; `Signature/` holds the minisign format, the hashes and the release keys |
| `src/Jellyfin.Plugin.Reader/Configuration` | The saved settings and the settings page |
| `tools/Jellyfin.Plugin.Reader.Sign` | `jellyfin-plugin-reader-sign`: release keys and signatures |
| `tools/Jellyfin.Plugin.Reader.Release` | `jellyfin-plugin-reader-release`: the release zip, its `.b3`, and the catalogue entry |
| `tests/Jellyfin.Plugin.Reader.Tests` | Unit tests (xUnit) |

## License

[PayBack License (PBL) v2.0](LICENSE). Ownership and revenue shares: [CONTRIBUTORS](CONTRIBUTORS).
