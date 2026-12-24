#!/usr/bin/env bash
# ------------------------------------------------------------------------------
#+ Authors: 	Ran# <ran.hash@proton.me>
#+ Created: 	2026/12/22 12:35:26.310295
#+ Revised: 	2026/12/24 01:08:09.915487
# ------------------------------------------------------------------------------

# The checks to run before every push, which GitHub also runs for pull requests: the
# locked restore, the format check, then the build and the tests. Warnings are errors (Directory.Build.props).
# Needs the .NET 9 SDK on PATH. Releases are not built here: they are made by hand (CONTRIBUTING.md).
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

dotnet restore --locked-mode
dotnet format --verify-no-changes
dotnet test -c Release --no-restore
