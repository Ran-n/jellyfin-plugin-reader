// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:13.356831
//+ Revised: 	2026/11/30 08:15:13.356831
// ------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Jellyfin.Data.Enums;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.Reader.Model;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.Reader.Library;

/// <summary>
/// Jellyfin's book libraries seen through the reader API: items, series, next item and progress.
/// </summary>
public sealed class BookLibrary
{
    private readonly ILibraryManager _libraryManager;
    private readonly IUserDataManager _userDataManager;

    /// <summary>
    /// Initializes a new instance of the <see cref="BookLibrary"/> class.
    /// </summary>
    /// <param name="libraryManager">Jellyfin's library.</param>
    /// <param name="userDataManager">Jellyfin's per-user progress.</param>
    public BookLibrary(ILibraryManager libraryManager, IUserDataManager userDataManager)
    {
        _libraryManager = libraryManager;
        _userDataManager = userDataManager;
    }

    /// <summary>
    /// Lists the book libraries the user can see.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <returns>The libraries, by name.</returns>
    public IReadOnlyList<LibraryDto> Libraries(User user) =>
        _libraryManager.GetUserRootFolder()
            .GetChildren(user, true)
            .OfType<CollectionFolder>()
            .Where(f => f.CollectionType == CollectionType.books)
            .OrderBy(f => f.SortName, NaturalComparer.Instance)
            .Select(f => new LibraryDto(f.Id, f.Name))
            .ToList();

    /// <summary>
    /// Lists the series of a library, with the user's progress.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="libraryId">The library.</param>
    /// <returns>The series and standalone books, by name.</returns>
    public IReadOnlyList<SeriesDto> Series(User user, Guid libraryId)
    {
        var items = Query(user, libraryId);
        return ReadingOrder.GroupSeries(items.Keys).Select(group => Summary(user, group, items)).ToList();
    }

    /// <summary>
    /// Lists the items of one series (or one standalone book) in reading order.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="libraryId">The library.</param>
    /// <param name="series">Series name, as <see cref="Series"/> returns it.</param>
    /// <returns>The items, or an empty list when there's no such series.</returns>
    public IReadOnlyList<ItemDto> Items(User user, Guid libraryId, string series)
    {
        var items = Query(user, libraryId);
        var group = ReadingOrder.GroupSeries(items.Keys)
            .FirstOrDefault(g => string.Equals(ReadingOrder.DisplayName(g[0]), series.Trim(), StringComparison.OrdinalIgnoreCase));
        return group is null ? [] : group.Select(e => Dto(user, e, items[e])).ToList();
    }

    /// <summary>
    /// Finds a book the user may read.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="id">Item id.</param>
    /// <returns>The item, or null when it doesn't exist, isn't a book or is hidden from the user.</returns>
    public Book? Find(User user, Guid id) => _libraryManager.GetItemById<Book>(id, user);

    /// <summary>
    /// Describes a book with the user's progress.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="book">The book.</param>
    /// <returns>The item.</returns>
    public ItemDto Describe(User user, Book book) => Dto(user, Entry(book), book);

    /// <summary>
    /// Finds the item after a book in its series, in the same library.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="book">The current book.</param>
    /// <returns>The next item, or null at the end of the series or for a standalone book.</returns>
    public ItemDto? Next(User user, Book book)
    {
        var entry = Entry(book);
        if (ReadingOrder.IsStandalone(entry))
        {
            return null;
        }

        foreach (var library in _libraryManager.GetCollectionFolders(book))
        {
            var items = Query(user, library.Id);
            var series = ReadingOrder.Sort(items.Keys.Where(e =>
                string.Equals(e.Series?.Trim(), entry.Series!.Trim(), StringComparison.OrdinalIgnoreCase)));
            if (ReadingOrder.Next(series, book.Id) is { } next)
            {
                return Dto(user, next, items[next]);
            }
        }

        return null;
    }

    /// <summary>
    /// Saves the user's progress in a book; finishing it marks it played.
    /// </summary>
    /// <param name="user">The user.</param>
    /// <param name="book">The book.</param>
    /// <param name="progress">Progress from the reader.</param>
    public void SaveProgress(User user, Book book, ProgressDto progress)
    {
        var data = _userDataManager.GetUserData(user, book)
            ?? throw new InvalidOperationException("Jellyfin returned no user data for " + book.Id);
        var percent = Math.Clamp(progress.Percent, 0, 100);
        data.Played = progress.Finished || data.Played;
        data.PlaybackPositionTicks = progress.Finished ? 0 : ProgressTicks.FromPercent(percent);
        data.LastPlayedDate = DateTime.UtcNow;
        var reason = progress.Finished ? UserDataSaveReason.PlaybackFinished : UserDataSaveReason.PlaybackProgress;
        _userDataManager.SaveUserData(user, book, data, reason, CancellationToken.None);
    }

    private static ReaderEntry Entry(Book book) => new(
        book.Id,
        book.Name ?? Path.GetFileNameWithoutExtension(book.Path),
        book.SeriesName,
        book.ParentIndexNumber,
        book.IndexNumber,
        book.SortName ?? book.Name ?? string.Empty,
        book.Path);

    private Dictionary<ReaderEntry, BaseItem> Query(User user, Guid libraryId)
    {
        var query = new InternalItemsQuery(user)
        {
            IncludeItemTypes = [BaseItemKind.Book],
            Recursive = true,
            ParentId = libraryId,
        };
        return _libraryManager.GetItemList(query)
            .OfType<Book>()
            .Where(b => !string.IsNullOrEmpty(b.Path))
            .ToDictionary(Entry, b => (BaseItem)b);
    }

    private SeriesDto Summary(User user, IReadOnlyList<ReaderEntry> group, Dictionary<ReaderEntry, BaseItem> items)
    {
        var unread = group.Where(e => !IsPlayed(user, items[e])).ToList();
        return new SeriesDto(
            ReadingOrder.DisplayName(group[0]),
            !ReadingOrder.IsStandalone(group[0]),
            group.Count,
            unread.Count,
            unread.Count > 0 ? unread[0].Id : null,
            group[0].Id);
    }

    private bool IsPlayed(User user, BaseItem item) => _userDataManager.GetUserData(user, item)?.Played ?? false;

    private ItemDto Dto(User user, ReaderEntry entry, BaseItem item)
    {
        var data = _userDataManager.GetUserData(user, item);
        return new ItemDto(
            entry.Id,
            entry.Name,
            ReadingOrder.IsStandalone(entry) ? null : entry.Series!.Trim(),
            entry.Volume,
            entry.Number,
            entry.Format,
            Path.GetFileName(entry.Path),
            item.Size,
            entry.Streamable,
            data?.Played ?? false,
            data is null || data.PlaybackPositionTicks <= 0 ? null : ProgressTicks.ToPercent(data.PlaybackPositionTicks));
    }
}
