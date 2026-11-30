/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:28.082844
+ Revised: 	2026/11/30 22:11:28.082844
*/

using System;
using System.Globalization;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>The status line on the plugin's settings page.</summary>
internal static class UpdateStatusText
{
    /// <summary>The line for the updater's state.</summary>
    /// <param name="status">The last check's result, if any.</param>
    /// <param name="checkedAt">When it ran.</param>
    /// <param name="installed">A version installed and waiting for a restart.</param>
    /// <param name="busy">Whether a check or download runs.</param>
    /// <returns>The sentence.</returns>
    public static string For(UpdateStatus? status, DateTimeOffset? checkedAt, string? installed, bool busy)
    {
        var name = ReleaseInfo.DisplayName;
        if (installed is not null)
        {
            return $"{name} {installed} is installed. It starts when Jellyfin restarts.";
        }

        if (busy)
        {
            return "Checking for updates…";
        }

        var at = checkedAt?.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture);
        return status?.Kind switch
        {
            null => "Not checked yet.",
            UpdateKind.UpToDate => $"{name} is up to date (checked {at}).",
            UpdateKind.Available => $"{name} {status.Version} is available (checked {at}).",
            UpdateKind.NoBuild => $"{name} {status.Version} is out, but has no download yet.",
            UpdateKind.Skipped => $"{name} {status.Version} is available; you chose to skip it (checked {at}).",
            _ => "Couldn't check for updates: " + string.Join("; ", status.Reasons ?? []) + ".",
        };
    }
}
