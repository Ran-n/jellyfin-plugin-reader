/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:19.283417
+ Revised: 	2026/11/30 22:11:19.283417
*/

using System;
using System.Reflection;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>Release names and the running version: one definition, used by the updater and the signing tool.</summary>
public static class ReleaseInfo
{
    /// <summary>The program name every release file starts with.</summary>
    public const string App = "jellyfin-plugin-reader";

    /// <summary>The display name.</summary>
    public const string DisplayName = "Reader plugin";

    /// <summary>The forge owner and repository, the same on GitHub and GitLab.</summary>
    public const string Repository = "Ran-n/jellyfin-plugin-reader";

    /// <summary>Gets the running version (major.minor.patch).</summary>
    public static Version Current { get; } = Trim(typeof(ReleaseInfo).Assembly.GetName().Version ?? new Version(0, 0, 0));

    /// <summary>The release zip's name for a version.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The file name.</returns>
    public static string AssetName(Version version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return $"{App}-{version.ToString(3)}.zip";
    }

    /// <summary>The checksum file's name for an asset.</summary>
    /// <param name="asset">The asset's name.</param>
    /// <returns>The file name.</returns>
    public static string ChecksumName(string asset) => asset + ".b3";

    /// <summary>The signature file's name for an asset.</summary>
    /// <param name="asset">The asset's name.</param>
    /// <returns>The file name.</returns>
    public static string SignatureName(string asset) => asset + ".minisig";

    private static Version Trim(Version version) => new(version.Major, version.Minor, Math.Max(0, version.Build));

    /// <summary>Gets the informational version attribute, for logs.</summary>
    /// <returns>The text.</returns>
    public static string Describe() =>
        typeof(ReleaseInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? Current.ToString(3);
}
