// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:15.103615
//+ Revised: 	2026/11/30 08:15:15.103615
// ------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Jellyfin.Plugin.Reader.Model;

namespace Jellyfin.Plugin.Reader.Library;

/// <summary>
/// Groups items into series and puts each series in reading order: volume, then number, then sort name.
/// </summary>
internal static class ReadingOrder
{
    /// <summary>
    /// Sorts items in reading order. Items without a number come after numbered ones.
    /// </summary>
    /// <param name="entries">Items of one series.</param>
    /// <returns>The items in reading order.</returns>
    public static IReadOnlyList<ReaderEntry> Sort(IEnumerable<ReaderEntry> entries) =>
        entries
            .OrderBy(e => e.Volume ?? 0)
            .ThenBy(e => e.Number ?? int.MaxValue)
            .ThenBy(e => e.SortName, NaturalComparer.Instance)
            .ToList();

    /// <summary>
    /// Groups items by series name (case-insensitive). A standalone book is a group of its own.
    /// </summary>
    /// <param name="entries">Items of one library.</param>
    /// <returns>Each group in reading order, groups sorted by name.</returns>
    public static IReadOnlyList<IReadOnlyList<ReaderEntry>> GroupSeries(IEnumerable<ReaderEntry> entries) =>
        entries
            .GroupBy(GroupKey, StringComparer.OrdinalIgnoreCase)
            .Select(g => Sort(g))
            .OrderBy(g => DisplayName(g[0]), NaturalComparer.Instance)
            .ToList();

    /// <summary>
    /// Gets the item after the given one in reading order.
    /// </summary>
    /// <param name="series">Items of the series, in reading order.</param>
    /// <param name="current">Id of the current item.</param>
    /// <returns>The next item, or null at the end or when the id isn't in the series.</returns>
    public static ReaderEntry? Next(IReadOnlyList<ReaderEntry> series, Guid current)
    {
        for (var i = 0; i < series.Count - 1; i++)
        {
            if (series[i].Id == current)
            {
                return series[i + 1];
            }
        }

        return null;
    }

    /// <summary>
    /// Gets a series' name, or a standalone book's own name.
    /// </summary>
    /// <param name="entry">Any item of the group.</param>
    /// <returns>The name shown for the group.</returns>
    public static string DisplayName(ReaderEntry entry) =>
        IsStandalone(entry) ? entry.Name : entry.Series!.Trim();

    /// <summary>
    /// Tells whether an item belongs to no series.
    /// </summary>
    /// <param name="entry">The item.</param>
    /// <returns>True when it has no series name.</returns>
    public static bool IsStandalone(ReaderEntry entry) => string.IsNullOrWhiteSpace(entry.Series);

    private static string GroupKey(ReaderEntry entry) =>
        IsStandalone(entry) ? "\0" + entry.Id.ToString("N", CultureInfo.InvariantCulture) : entry.Series!.Trim();
}
