<!--
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 08:15:19.458831
+ Revised: 	2026/11/30 16:54:31.412283
-->

# Changelog

All notable changes to this project are documented in this file.
The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

## [0.1.0] - 2026-11-30

### Added

- Added the /Reader API: the user's book libraries, series in reading order and their items
- Added the next item of a series, answering 204 when there's none yet
- Added page streaming for CBZ files: page count and each page image
- Added reading progress per user, where finished marks the item played
- Added whole-file downloads with range requests
- Added HTTP Basic login (the one e-readers keep for OPDS), remembered for ten minutes, besides Jellyfin access tokens
