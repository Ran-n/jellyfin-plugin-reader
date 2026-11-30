/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:18.313965
+ Revised: 	2026/11/30 22:11:18.313965
*/

using System;
using System.Threading.Tasks;
using Jellyfin.Data;
using Jellyfin.Database.Implementations.Entities;
using Jellyfin.Database.Implementations.Enums;
using MediaBrowser.Common.Extensions;
using MediaBrowser.Controller.Authentication;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;

namespace Jellyfin.Plugin.Reader.Api;

/// <summary>
/// Finds the user of a request: HTTP Basic (the login e-readers already store for OPDS),
/// or a normal Jellyfin access token.
/// </summary>
public sealed partial class ReaderAuthenticator
{
    private readonly IUserManager _userManager;
    private readonly IAuthorizationContext _authorizationContext;
    private readonly CredentialCache _cache;
    private readonly ILogger<ReaderAuthenticator> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReaderAuthenticator"/> class.
    /// </summary>
    /// <param name="userManager">Jellyfin's users.</param>
    /// <param name="authorizationContext">Jellyfin's token check.</param>
    /// <param name="cache">Recently checked Basic headers.</param>
    /// <param name="logger">Logger.</param>
    public ReaderAuthenticator(
        IUserManager userManager,
        IAuthorizationContext authorizationContext,
        CredentialCache cache,
        ILogger<ReaderAuthenticator> logger)
    {
        _userManager = userManager;
        _authorizationContext = authorizationContext;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// Authenticates a request.
    /// </summary>
    /// <param name="context">The HTTP request.</param>
    /// <returns>The user, or null when the request carries no valid login.</returns>
    public async Task<User?> AuthenticateAsync(HttpContext context)
    {
        string header = context.Request.Headers[HeaderNames.Authorization].ToString();
        var credentials = BasicCredentials.Parse(header);
        if (credentials is null)
        {
            return await TokenUserAsync(context).ConfigureAwait(false);
        }

        // A user disabled since the login was cached loses access at once, not when the cache entry expires.
        if (_cache.Find(header) is { } cachedId && _userManager.GetUserById(cachedId) is { } cached
            && !cached.HasPermission(PermissionKind.IsDisabled))
        {
            return cached;
        }

        var remote = context.GetNormalizedRemoteIP().ToString();
        User? user;
        try
        {
            user = await _userManager.AuthenticateUser(credentials.UserName, credentials.Password, remote, false)
                .ConfigureAwait(false);
        }
        catch (Exception e) when (e is AuthenticationException or SecurityException)
        {
            user = null;
        }

        if (user is null)
        {
            LogWrongLogin(_logger, credentials.UserName, remote);
            return null;
        }

        _cache.Add(header, user.Id);
        return user;
    }

    // As in Jellyfin's own API: an API key or an administrator's token may act for the user named by userId.
    private async Task<User?> TokenUserAsync(HttpContext context)
    {
        var info = await _authorizationContext.GetAuthorizationInfo(context).ConfigureAwait(false);
        if (!info.IsAuthenticated)
        {
            return null;
        }

        var mayActForOthers = info.IsApiKey || (info.User?.HasPermission(PermissionKind.IsAdministrator) ?? false);
        if (mayActForOthers && Guid.TryParse(context.Request.Query["userId"].ToString(), out var userId))
        {
            return _userManager.GetUserById(userId);
        }

        return info.User;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reader: wrong login for {UserName} from {Remote}")]
    private static partial void LogWrongLogin(ILogger logger, string userName, string remote);
}
