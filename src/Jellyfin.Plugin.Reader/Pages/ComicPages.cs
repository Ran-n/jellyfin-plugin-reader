// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:16.646780
//+ Revised: 	2026/11/30 08:15:16.646780
// ------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Jellyfin.Plugin.Reader.Library;

namespace Jellyfin.Plugin.Reader.Pages;

/// <summary>
/// Reads the page images of a CBZ (zip) file in reading order.
/// </summary>
internal static class ComicPages
{
    private static readonly Dictionary<string, string> ImageTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".bmp"] = "image/bmp",
    };

    /// <summary>
    /// Lists the page entries: image files, skipping folders and macOS metadata, in natural name order.
    /// </summary>
    /// <param name="archive">The open archive.</param>
    /// <returns>The page entries in reading order.</returns>
    public static IReadOnlyList<ZipArchiveEntry> List(ZipArchive archive) =>
        archive.Entries
            .Where(e => e.Length > 0 && IsImage(e.FullName) && !e.FullName.StartsWith("__MACOSX/", StringComparison.Ordinal))
            .OrderBy(e => e.FullName, NaturalComparer.Instance)
            .ToList();

    /// <summary>
    /// Gets the media type of an image file name.
    /// </summary>
    /// <param name="name">File name.</param>
    /// <returns>The media type, or application/octet-stream.</returns>
    public static string ContentType(string name) =>
        ImageTypes.TryGetValue(Path.GetExtension(name), out var type) ? type : "application/octet-stream";

    /// <summary>
    /// Copies one page into memory, so the archive is closed before the response is sent.
    /// </summary>
    /// <param name="path">The CBZ file.</param>
    /// <param name="index">Page number, from 0.</param>
    /// <returns>The image bytes and media type, or null when there's no such page.</returns>
    public static (byte[] Data, string ContentType)? Read(string path, int index)
    {
        using var archive = ZipFile.OpenRead(path);
        var pages = List(archive);
        if (index < 0 || index >= pages.Count)
        {
            return null;
        }

        var entry = pages[index];
        using var input = entry.Open();
        using var buffer = new MemoryStream((int)Math.Min(entry.Length, int.MaxValue));
        input.CopyTo(buffer);
        return (buffer.ToArray(), ContentType(entry.FullName));
    }

    /// <summary>
    /// Counts the pages of a CBZ file.
    /// </summary>
    /// <param name="path">The CBZ file.</param>
    /// <returns>The number of pages.</returns>
    public static int Count(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        return List(archive).Count;
    }

    private static bool IsImage(string name) => ImageTypes.ContainsKey(Path.GetExtension(name));
}
