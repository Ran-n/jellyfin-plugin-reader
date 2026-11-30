// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:13.201141
//+ Revised: 	2026/11/30 08:15:13.201141
// ------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Plugin.Reader.Library;
using Jellyfin.Plugin.Reader.Model;
using Jellyfin.Plugin.Reader.Pages;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.Reader.Api;

/// <summary>
/// Reader API under /Reader. Every call needs a login: HTTP Basic or a Jellyfin access token.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("Reader")]
[Produces("application/json")]
public class ReaderController : ControllerBase
{
    private readonly ReaderAuthenticator _authenticator;
    private readonly BookLibrary _library;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReaderController"/> class.
    /// </summary>
    /// <param name="authenticator">Finds the request's user.</param>
    /// <param name="library">The book libraries.</param>
    public ReaderController(ReaderAuthenticator authenticator, BookLibrary library)
    {
        _authenticator = authenticator;
        _library = library;
    }

    /// <summary>Lists the book libraries the user can see.</summary>
    /// <returns>The libraries.</returns>
    [HttpGet("Libraries")]
    public Task<ActionResult<IReadOnlyList<LibraryDto>>> GetLibraries() =>
        WithUser<IReadOnlyList<LibraryDto>>(user => Ok(_library.Libraries(user)));

    /// <summary>Lists a library's series and standalone books.</summary>
    /// <param name="libraryId">The library.</param>
    /// <returns>The series.</returns>
    [HttpGet("Libraries/{libraryId}/Series")]
    public Task<ActionResult<IReadOnlyList<SeriesDto>>> GetSeries([FromRoute] Guid libraryId) =>
        WithUser<IReadOnlyList<SeriesDto>>(user => Ok(_library.Series(user, libraryId)));

    /// <summary>Lists a series' items in reading order.</summary>
    /// <param name="libraryId">The library.</param>
    /// <param name="series">Series name, as the series list gives it.</param>
    /// <returns>The items.</returns>
    [HttpGet("Libraries/{libraryId}/Items")]
    public Task<ActionResult<IReadOnlyList<ItemDto>>> GetItems([FromRoute] Guid libraryId, [FromQuery] string series) =>
        WithUser<IReadOnlyList<ItemDto>>(user => Ok(_library.Items(user, libraryId, series)));

    /// <summary>Describes one item.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The item.</returns>
    [HttpGet("Items/{itemId}")]
    public Task<ActionResult<ItemDto>> GetItem([FromRoute] Guid itemId) =>
        WithBook<ItemDto>(itemId, (user, book) => Ok(_library.Describe(user, book)));

    /// <summary>Gets the item after this one in its series.</summary>
    /// <param name="itemId">The current item.</param>
    /// <returns>The next item, or 204 when there's none (yet).</returns>
    [HttpGet("Items/{itemId}/Next")]
    public Task<ActionResult<ItemDto>> GetNext([FromRoute] Guid itemId) =>
        WithBook<ItemDto>(itemId, (user, book) =>
            _library.Next(user, book) is { } next ? Ok(next) : NoContent());

    /// <summary>Downloads the whole file (range requests allowed).</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The file.</returns>
    [HttpGet("Items/{itemId}/File")]
    [Produces("application/octet-stream")]
    public Task<ActionResult<Stream>> GetFile([FromRoute] Guid itemId) =>
        WithBook<Stream>(itemId, (_, book) =>
            PhysicalFile(book.Path, MimeTypes.GetMimeType(book.Path), Path.GetFileName(book.Path), true));

    /// <summary>Counts the pages of a streamable (CBZ) item.</summary>
    /// <param name="itemId">The item.</param>
    /// <returns>The page count, or 409 when the item can't be streamed.</returns>
    [HttpGet("Items/{itemId}/Pages")]
    public Task<ActionResult<PagesDto>> GetPages([FromRoute] Guid itemId) =>
        WithStreamable<PagesDto>(itemId, book => Ok(new PagesDto(ComicPages.Count(book.Path))));

    /// <summary>Gets one page image of a streamable (CBZ) item.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="page">Page number, from 0.</param>
    /// <returns>The image.</returns>
    [HttpGet("Items/{itemId}/Pages/{page}")]
    [Produces("image/jpeg", "image/png", "image/webp", "image/gif", "image/bmp")]
    public Task<ActionResult<Stream>> GetPage([FromRoute] Guid itemId, [FromRoute] int page) =>
        WithStreamable<Stream>(itemId, book =>
            ComicPages.Read(book.Path, page) is { } image ? File(image.Data, image.ContentType) : NotFound());

    /// <summary>Saves the user's progress; finished marks the item played.</summary>
    /// <param name="itemId">The item.</param>
    /// <param name="progress">Percent 0–100 and whether the end was reached.</param>
    /// <returns>The item with its new progress.</returns>
    [HttpPost("Items/{itemId}/Progress")]
    [Consumes("application/json")]
    public Task<ActionResult<ItemDto>> PostProgress([FromRoute] Guid itemId, [FromBody] ProgressDto progress) =>
        WithBook<ItemDto>(itemId, (user, book) =>
        {
            _library.SaveProgress(user, book, progress);
            return Ok(_library.Describe(user, book));
        });

    private async Task<ActionResult<T>> WithUser<T>(Func<User, ActionResult<T>> action)
    {
        var user = await _authenticator.AuthenticateAsync(HttpContext).ConfigureAwait(false);
        if (user is null)
        {
            Response.Headers.WWWAuthenticate = "Basic realm=\"Jellyfin\", charset=\"UTF-8\"";
            return StatusCode(StatusCodes.Status401Unauthorized);
        }

        return action(user);
    }

    private Task<ActionResult<T>> WithBook<T>(Guid itemId, Func<User, Book, ActionResult<T>> action) =>
        WithUser<T>(user => _library.Find(user, itemId) is { } book && System.IO.File.Exists(book.Path)
            ? action(user, book)
            : NotFound());

    private Task<ActionResult<T>> WithStreamable<T>(Guid itemId, Func<Book, ActionResult<T>> action) =>
        WithBook<T>(itemId, (_, book) => book.Path.EndsWith(".cbz", StringComparison.OrdinalIgnoreCase)
            ? action(book)
            : Conflict("Only CBZ files can be streamed page by page; download the file instead."));
}
