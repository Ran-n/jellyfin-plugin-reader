<!--
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 08:15:19.458831
+ Revised: 	2026/12/24 00:56:13.396942
-->

# Changelog

All notable changes to this project are documented in this file.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Changed

- Changed the checks to one script, `tools/ci.sh`, run on the PC before each push; GitHub runs it for version tags, pull requests and by hand, and its actions moved to Node 24

### Removed

- Removed the GitLab pipeline, which repeated those checks
- Removed the Codeberg link from the settings page's About section and Codeberg from the release steps; the plugin is published on GitHub and GitLab only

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
