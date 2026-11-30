// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:16.182005
//+ Revised: 	2026/11/30 08:15:16.182005
// ------------------------------------------------------------------------------

using System;

namespace Jellyfin.Plugin.Reader.Model;

/// <summary>
/// One book, comic issue or manga chapter, as the reader API sees it.
/// </summary>
/// <param name="Id">Jellyfin item id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Series">Series name, or null for a standalone book.</param>
/// <param name="Volume">Volume number (Jellyfin's parent index), if any.</param>
/// <param name="Number">Number in the series (Jellyfin's index), if any.</param>
/// <param name="SortName">Jellyfin's sort name, the last tie-breaker.</param>
/// <param name="Path">File on the server.</param>
public sealed record ReaderEntry(
    Guid Id,
    string Name,
    string? Series,
    int? Volume,
    int? Number,
    string SortName,
    string Path)
{
    /// <summary>
    /// Gets the file format: the extension in lower case without the dot ("cbz", "epub").
    /// </summary>
    public string Format => System.IO.Path.GetExtension(Path).TrimStart('.').ToLowerInvariant();

    /// <summary>
    /// Gets a value indicating whether the pages can be streamed one by one.
    /// </summary>
    public bool Streamable => Format == "cbz";
}
