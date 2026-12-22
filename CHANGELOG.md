<!--
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 08:15:19.458831
+ Revised: 	2026/12/22 16:00:39.694508
-->

# Changelog

All notable changes to this project are documented in this file.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Changed

- GitLab runs its pipeline only for main, tags, merge requests and by hand, not for every push, to save its scarce free CI minutes; GitHub still checks every push (2026-12-22)
- Changed continuous integration on GitHub and GitLab to run `tools/ci.sh`, which can also be run locally before pushing, and changed the GitHub actions to their Node 24 versions

## [0.2.0] - 2026-11-30

### Added

- Added the updater: once a day the plugin asks GitHub and GitLab for a newer release; the settings page installs it beside the running version after checking its minisign signature and BLAKE3 checksum before and after the download, and it starts when Jellyfin restarts
- Added the plugin's settings page with Updates (version, last check, Check for updates automatically, Check now, Update, Skip this version, Stop skipping) and About
- Added the scheduled task Check for Reader plugin updates, and admin-only endpoints under `/Reader/Update`
- Added Jellyfin's plugin catalogue file `manifest.json`, so the plugin can be installed and updated from Dashboard › Plugins › Repositories
- Added `.minisig` signatures to every release file, with the release keys in the README to check a download by hand
- Added the tools `jellyfin-plugin-reader-sign` and `jellyfin-plugin-reader-release`, and a Releases section in CONTRIBUTING
- Added continuous integration on GitHub and GitLab running the build and the tests

### Changed

- Changed the release zip to carry `BouncyCastle.Cryptography.dll`, which the signature checks use, listed in `meta.json`

### Fixed

- Fixed a user disabled in Jellyfin keeping access for up to ten minutes through a recently checked Basic login

## [0.1.0] - 2026-11-30

### Added

- Added the /Reader API: the user's book libraries, series in reading order and their items
- Added the next item of a series, answering 204 when there's none yet
- Added page streaming for CBZ files: page count and each page image
- Added reading progress per user, where finished marks the item played
- Added whole-file downloads with range requests
- Added HTTP Basic login (the one e-readers keep for OPDS), remembered for ten minutes, besides Jellyfin access tokens
