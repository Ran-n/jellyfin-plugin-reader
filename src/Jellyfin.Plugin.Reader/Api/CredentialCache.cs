// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:12.457086
//+ Revised: 	2026/11/30 08:15:12.457086
// ------------------------------------------------------------------------------

using System;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace Jellyfin.Plugin.Reader.Api;

/// <summary>
/// Remembers recently checked Basic headers for a few minutes. Checking a password is slow on purpose,
/// and a streamed comic sends one request per page. Only a hash of each header is kept.
/// </summary>
public sealed class CredentialCache
{
    private const int MaxEntries = 256;
    private readonly ConcurrentDictionary<string, (Guid UserId, DateTime Expires)> _entries = new();
    private readonly Func<DateTime> _now;

    /// <summary>
    /// Initializes a new instance of the <see cref="CredentialCache"/> class.
    /// </summary>
    public CredentialCache()
        : this(() => DateTime.UtcNow)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CredentialCache"/> class with a clock (for tests).
    /// </summary>
    /// <param name="now">Returns the current UTC time.</param>
    internal CredentialCache(Func<DateTime> now) => _now = now;

    /// <summary>Gets how long a checked header is trusted.</summary>
    public static TimeSpan Lifetime { get; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Looks up a header checked recently.
    /// </summary>
    /// <param name="header">The Authorization header.</param>
    /// <returns>The user id, or null when unknown or expired.</returns>
    public Guid? Find(string header)
    {
        var key = Key(header);
        if (_entries.TryGetValue(key, out var entry) && entry.Expires > _now())
        {
            return entry.UserId;
        }

        _entries.TryRemove(key, out _);
        return null;
    }

    /// <summary>
    /// Remembers a header whose password was right.
    /// </summary>
    /// <param name="header">The Authorization header.</param>
    /// <param name="userId">The user it belongs to.</param>
    public void Add(string header, Guid userId)
    {
        if (_entries.Count >= MaxEntries)
        {
            _entries.Clear();
        }

        _entries[Key(header)] = (userId, _now() + Lifetime);
    }

    private static string Key(string header) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(header)));
}
