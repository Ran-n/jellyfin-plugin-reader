/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:25.080401
+ Revised: 	2026/11/30 22:11:25.080401
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>
/// Puts a checked release zip into its own version folder beside the running plugin
/// (plugins/Reader_X.Y.Z.0). Jellyfin loads the newest version folder at its next start and deletes the
/// older ones, so the running copy is never touched.
/// </summary>
internal static class UpdateInstall
{
    /// <summary>Prefix of downloads in the cache folder.</summary>
    public const string Prefix = ReleaseInfo.App + "-update-";

    /// <summary>Unpacks zip for version into pluginsPath; returns the folder. Throws InvalidDataException with a reason.</summary>
    public static string Apply(string zip, string pluginsPath, SemVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        var target = Path.Combine(pluginsPath, $"Reader_{version.Major}.{version.Minor}.{version.Patch}.0");
        var staging = target + ".new";
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, true);
        }

        try
        {
            Unpack(zip, staging, version);
            if (Directory.Exists(target))
            {
                Directory.Delete(target, true);
            }

            Directory.Move(staging, target);
            return target;
        }
        catch
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, true);
            }

            throw;
        }
    }

    /// <summary>Deletes downloads older than 40 minutes (a younger one may still be arriving); other files stay.</summary>
    public static void Sweep(string folder, DateTime now)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(folder, Prefix + "*"))
        {
            if (now - File.GetLastWriteTimeUtc(file) > TimeSpan.FromMinutes(40))
            {
                File.Delete(file);
            }
        }
    }

    private static void Unpack(string zip, string staging, SemVersion version)
    {
        using var archive = ZipFile.OpenRead(zip);
        var names = new HashSet<string>(StringComparer.Ordinal);
        Directory.CreateDirectory(staging);
        foreach (var entry in archive.Entries)
        {
            // Only plain files at the top of the zip: no folders, no way out of the version folder.
            if (entry.FullName.Contains('/', StringComparison.Ordinal) || entry.FullName.Contains('\\', StringComparison.Ordinal)
                || entry.FullName is "" or "." or "..")
            {
                throw new InvalidDataException("the zip holds a file outside the plugin folder");
            }

            entry.ExtractToFile(Path.Combine(staging, entry.FullName));
            names.Add(entry.FullName);
        }

        if (!names.Contains("meta.json") || !names.Contains("Jellyfin.Plugin.Reader.dll"))
        {
            throw new InvalidDataException("the zip isn't the Reader plugin");
        }

        CheckMeta(Path.Combine(staging, "meta.json"), version, names);
    }

    private static void CheckMeta(string path, SemVersion version, HashSet<string> names)
    {
        try
        {
            CheckMetaFields(path, version, names);
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new InvalidDataException("the zip's meta.json isn't readable");
        }
    }

    private static void CheckMetaFields(string path, SemVersion version, HashSet<string> names)
    {
        using var meta = JsonDocument.Parse(File.ReadAllText(path));
        var root = meta.RootElement;
        var expected = $"{version.Major}.{version.Minor}.{version.Patch}.0";
        if (root.GetProperty("guid").GetString() != ReaderPlugin.PluginId.ToString() || root.GetProperty("version").GetString() != expected)
        {
            throw new InvalidDataException("the zip's meta.json is for another plugin or version");
        }

        if (root.GetProperty("assemblies").EnumerateArray().Any(a => !names.Contains(a.GetString() ?? string.Empty)))
        {
            throw new InvalidDataException("the zip lacks an assembly its meta.json lists");
        }
    }
}
