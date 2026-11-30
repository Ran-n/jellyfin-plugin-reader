// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:14.474944
//+ Revised: 	2026/11/30 08:15:14.474944
// ------------------------------------------------------------------------------

using System;

namespace Jellyfin.Plugin.Reader.Library;

/// <summary>
/// Books have no running time, so the reader keeps a book's progress in Jellyfin's playback position
/// as hundredths of a percent (50 % = 5000 ticks).
/// </summary>
internal static class ProgressTicks
{
    /// <summary>Converts a percent (0-100) to ticks.</summary>
    /// <param name="percent">Progress.</param>
    /// <returns>The ticks to store.</returns>
    public static long FromPercent(double percent) => (long)Math.Round(Math.Clamp(percent, 0, 100) * 100);

    /// <summary>Converts stored ticks back to a percent.</summary>
    /// <param name="ticks">Stored ticks.</param>
    /// <returns>Progress 0-100.</returns>
    public static double ToPercent(long ticks) => Math.Clamp(ticks / 100.0, 0, 100);
}
