// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:15.558226
//+ Revised: 	2026/11/30 08:15:15.558226
// ------------------------------------------------------------------------------

using System;

namespace Jellyfin.Plugin.Reader.Model;

/// <summary>A book library the user can see.</summary>
/// <param name="Id">Library id.</param>
/// <param name="Name">Library name.</param>
public sealed record LibraryDto(Guid Id, string Name);

/// <summary>An item with the user's progress.</summary>
/// <param name="Id">Item id.</param>
/// <param name="Name">Display name.</param>
/// <param name="Series">Series name, or null.</param>
/// <param name="Volume">Volume number, or null.</param>
/// <param name="Number">Number in the series, or null.</param>
/// <param name="Format">File extension in lower case.</param>
/// <param name="FileName">File name on the server.</param>
/// <param name="Size">File size in bytes, or null when unknown.</param>
/// <param name="Streamable">Whether pages can be streamed.</param>
/// <param name="Played">Whether the user finished it.</param>
/// <param name="Percent">Progress 0–100, or null when never opened.</param>
public sealed record ItemDto(
    Guid Id,
    string Name,
    string? Series,
    int? Volume,
    int? Number,
    string Format,
    string FileName,
    long? Size,
    bool Streamable,
    bool Played,
    double? Percent);

/// <summary>A series (or a standalone book) in a library.</summary>
/// <param name="Name">Series name, or the book's name when standalone.</param>
/// <param name="IsSeries">False for a standalone book.</param>
/// <param name="Count">Number of items.</param>
/// <param name="Unread">Items not finished yet.</param>
/// <param name="NextId">First item not finished, in reading order, or null when all are.</param>
/// <param name="FirstId">First item in reading order.</param>
public sealed record SeriesDto(string Name, bool IsSeries, int Count, int Unread, Guid? NextId, Guid FirstId);

/// <summary>The pages of a streamable item.</summary>
/// <param name="Count">Number of pages.</param>
public sealed record PagesDto(int Count);

/// <summary>Progress reported by a reader.</summary>
/// <param name="Percent">Progress 0–100.</param>
/// <param name="Finished">Whether the user reached the end.</param>
public sealed record ProgressDto(double Percent, bool Finished);
