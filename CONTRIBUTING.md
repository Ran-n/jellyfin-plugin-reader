<!--
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 08:15:19.617430
+ Revised: 	2026/12/22 12:35:43.141973
-->

Thank you for your interest in contributing.

---

## Table of Contents

- [Code of Conduct](#code-of-conduct)
- [Reporting Bugs](#reporting-bugs)
- [Suggesting Features](#suggesting-features)
- [Submitting Changes](#submitting-changes)
- [Code Style](#code-style)
- [Commit Style](#commit-style)
- [Releases](#releases)
- [License](#license)

---

## Code of Conduct

Treat everyone with respect. Harassment, discrimination, personal attacks, and bad-faith participation are not acceptable.
Discuss ideas and technical decisions constructively, and respect people's privacy.
For conduct concerns or reports unsuitable for public discussion, contact the maintainer using the Founder's Email field
in [CONTRIBUTORS](CONTRIBUTORS).

---

## Reporting Bugs

Open an issue on [GitHub](https://github.com/Ran-n/jellyfin-plugin-reader/issues) containing:

- A clear, specific title
- The call you made and its answer (status code and body), with addresses, tokens and passwords removed
- Expected behavior and actual behavior
- Your Jellyfin version and the plugin's version
- The lines mentioning `Reader` from Jellyfin's log

Search existing reports first.

---

## Suggesting Features

Open an issue that describes the problem, your proposed solution, and the alternatives you considered.

---

## Submitting Changes

1. Fork the repository and clone your fork.
2. Create a focused branch from `main`.
3. Make the change, add tests, and update the relevant documentation.
4. Update the changelog when preparing the commit, then commit using the style below.
5. Open a pull request against `main`.
6. Describe why the change is needed and how you verified it (against which Jellyfin version).

Run `bash tools/ci.sh` from the repository root before you push. It is the same script CI runs: the locked
restore, the format check, then the build and the tests with warnings as errors. It needs the .NET 9 SDK.

Keep each pull request focused on one concern.
Do not include credentials, server addresses, private configuration, or unrelated generated files.

---

## Code Style

- Logic that needs no Jellyfin service (ordering, parsing, pages) is a static class with unit tests.
- Jellyfin queries and progress go in `Library/BookLibrary.cs`; the controller only checks the login and maps answers.
- A new endpoint needs a README row and a CHANGELOG line.
- A method has at most 40 code lines and at most 4 parameters; nesting is at most 3 blocks deep.
- Log with `LoggerMessage` methods; never log passwords or tokens.
- The updater lives in `Update/`: its rules are plain classes tested without Jellyfin; `UpdateService` only holds the state.

---

## Commit Style

Use a bracketed prefix in the title and a Conventional Commits body.

| Title prefix | Conventional Commits type | Purpose |
| --- | --- | --- |
| `[A]` | `feat` | Add a feature |
| `[R]` | `refactor` | Restructure existing code |
| `[F]` | `fix` | Fix a defect |
| `[D]` | `docs` | Change documentation |
| `[T]` | `test` | Add or change tests |
| `[C]` | `chore` | Maintain repository tooling or configuration |
| `[P]` | `perf` | Improve performance |
| `[B]` | `build` | Change builds or dependencies |
| `[S]` | `style` | Change formatting or code style |

Rules:

- Use the bracketed prefix in the title; do not replace it with a Conventional Commits prefix.
- Use a lowercase imperative verb in the Conventional Commits body; scope is optional.
- Identify breaking changes with `feat!` / `fix!` in the body or a `BREAKING CHANGE:` footer.
- Never add a `Co-Authored-By` line.
- Update [CHANGELOG.md](CHANGELOG.md) in the same commit.

Example:

```text
[F] Answer 404 for a page past the last one

fix: return not found instead of an empty image when the page number is too high
```

---

## Releases

A release is `jellyfin-plugin-reader-<version>.zip` (the plugin's dlls and `meta.json`) with `<zip>.b3`
(one `b3sum` line) and `<zip>.minisig` (minisign's format) beside it, on GitHub, GitLab and Codeberg. The
plugin's updater offers nothing that lacks either file.

1. Promote the changelog's `[Unreleased]` section; set the version in `Directory.Build.props` and `meta.json`.
2. Commit, tag `v<version>`, push the commit and the tag to every remote.
3. From the tag's checkout (`publish`, not `build`: only it copies BouncyCastle beside the plugin):

   ```
   dotnet publish src/Jellyfin.Plugin.Reader -c Release -o dist/build
   dotnet run -c Release --project tools/Jellyfin.Plugin.Reader.Release -- zip dist/build dist
   gpg --batch -q -d ~/.release-keys/jellyfin-plugin-reader-release-signing.key.gpg \
     | dotnet run -c Release --project tools/Jellyfin.Plugin.Reader.Sign -- sign - dist/jellyfin-plugin-reader-<version>.zip
   dotnet run -c Release --project tools/Jellyfin.Plugin.Reader.Sign -- verify dist/jellyfin-plugin-reader-<version>.zip
   ```

   With the key in KeePassXC instead: `keepassxc-cli show -s -a Password <db> "<entry>"` piped the same way.
4. Create the release on every forge with the three files and that version's changelog section as notes.
5. Add the version to Jellyfin's catalogue file and commit it:
   `dotnet run -c Release --project tools/Jellyfin.Plugin.Reader.Release -- manifest dist/<zip> manifest.json "<changes>"`.

The signing key never goes to CI or a forge. The second key in `Update/Signature/ReleaseKeys.cs` is a
backup kept apart: if the signing key is lost or stolen, sign the next release with the backup and ship
in it a new key list (the backup first, then a new backup).

---

## License

Contributions are governed by the [PayBack License (PBL) v2.0](LICENSE).
Personal and non-commercial use is free; commercial use is subject to its revenue-sharing terms.

Contributing does not transfer your copyright. Non-trivial contributions may entitle you to revenue sharing,
subject to listing in [CONTRIBUTORS](CONTRIBUTORS) and the license's quorum-vote process.
