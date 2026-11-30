// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:12.277133
//+ Revised: 	2026/11/30 08:15:12.277133
// ------------------------------------------------------------------------------

using System;
using System.Net.Http.Headers;
using System.Text;

namespace Jellyfin.Plugin.Reader.Api;

/// <summary>
/// A user name and password from an HTTP Basic Authorization header.
/// </summary>
/// <param name="UserName">The user name.</param>
/// <param name="Password">The password.</param>
internal sealed record BasicCredentials(string UserName, string Password)
{
    /// <summary>
    /// Parses an Authorization header value.
    /// </summary>
    /// <param name="header">The header value, e.g. "Basic dXNlcjpwYXNz".</param>
    /// <returns>The credentials, or null when the header isn't valid Basic authentication.</returns>
    public static BasicCredentials? Parse(string? header)
    {
        if (string.IsNullOrWhiteSpace(header)
            || !AuthenticationHeaderValue.TryParse(header, out var value)
            || !string.Equals(value.Scheme, "Basic", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrEmpty(value.Parameter))
        {
            return null;
        }

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(Convert.FromBase64String(value.Parameter));
        }
        catch (FormatException)
        {
            return null;
        }

        var colon = decoded.IndexOf(':', StringComparison.Ordinal);
        return colon <= 0 ? null : new BasicCredentials(decoded[..colon], decoded[(colon + 1)..]);
    }
}
