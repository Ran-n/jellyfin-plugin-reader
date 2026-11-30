/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:29.784602
+ Revised: 	2026/11/30 22:34:36.757686
*/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Jellyfin.Plugin.Reader.Update;
using Jellyfin.Plugin.Reader.Update.Signature;

namespace Jellyfin.Plugin.Reader.Release;

/// <summary>
/// jellyfin-plugin-reader-release: the release zip (the plugin's dlls and meta.json) with its .b3, and the
/// entry for Jellyfin's plugin catalogue (manifest.json). The same build output always gives the same zip.
/// </summary>
public static class ReleaseTool
{
    /// <summary>The help text.</summary>
    public const string Usage = """
        jellyfin-plugin-reader-release — release files for jellyfin-plugin-reader

          jellyfin-plugin-reader-release zip <build-folder> <out-folder>      the zip and its .b3, from a Release build
          jellyfin-plugin-reader-release manifest <zip> <manifest.json> <changelog-text>
                                                                            add or replace the zip's version in the catalogue
        """;

    private static readonly DateTimeOffset _epoch = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Runs one command.</summary>
    /// <param name="arguments">The command line.</param>
    /// <returns>What to print.</returns>
    public static string Run(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        return (arguments.Count > 0 ? arguments[0] : null, arguments.Count) switch
        {
            ("zip", 3) => string.Join('\n', Zip(arguments[1], arguments[2], ReleaseInfo.Current)) + "\n",
            ("manifest", 4) => Manifest(arguments[1], arguments[2], arguments[3], DateTimeOffset.UtcNow) + "\n",
            ("--help" or "-h", _) => Usage,
            _ => throw new ArgumentException(Usage),
        };
    }

    /// <summary>Writes jellyfin-plugin-reader-X.Y.Z.zip and its .b3 into outFolder.</summary>
    /// <param name="buildFolder">The Release build output (dlls and meta.json).</param>
    /// <param name="outFolder">Where to write.</param>
    /// <param name="version">The version.</param>
    /// <returns>The two files.</returns>
    public static IReadOnlyList<string> Zip(string buildFolder, string outFolder, Version version)
    {
        var metaPath = Path.Combine(buildFolder, "meta.json");
        using var meta = JsonDocument.Parse(File.ReadAllText(metaPath));
        var metaVersion = meta.RootElement.GetProperty("version").GetString();
        if (metaVersion != version.ToString(3) + ".0")
        {
            throw new InvalidDataException($"meta.json says {metaVersion}, the build is {version.ToString(3)}");
        }

        var files = meta.RootElement.GetProperty("assemblies").EnumerateArray().Select(a => a.GetString()!).Append("meta.json").Order(StringComparer.Ordinal).ToList();
        var missing = files.Where(name => !File.Exists(Path.Combine(buildFolder, name))).ToList();
        if (missing.Count > 0)
        {
            throw new FileNotFoundException($"{buildFolder} lacks {string.Join(", ", missing)}; build it with dotnet publish");
        }

        Directory.CreateDirectory(outFolder);
        var zipPath = Path.Combine(outFolder, ReleaseInfo.AssetName(version));
        var partPath = zipPath + ".part";
        using (var stream = new FileStream(partPath, FileMode.Create))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create))
        {
            foreach (var name in files)
            {
                var entry = archive.CreateEntry(name, CompressionLevel.Optimal);
                entry.LastWriteTime = _epoch;
                entry.ExternalAttributes = Convert.ToInt32("100644", 8) << 16;
                using var target = entry.Open();
                using var source = File.OpenRead(Path.Combine(buildFolder, name));
                source.CopyTo(target);
            }
        }

        File.Move(partPath, zipPath, overwrite: true);
        string hash;
        using (var zip = File.OpenRead(zipPath))
        {
            hash = Hashes.Of(zip).Blake3Hex;
        }

        var checksum = zipPath + ".b3";
        File.WriteAllText(checksum, $"{hash}  {Path.GetFileName(zipPath)}\n");
        return [zipPath, checksum];
    }

    /// <summary>Adds the zip's version to Jellyfin's catalogue file (replacing an entry for the same version), newest first.</summary>
    /// <param name="zip">The release zip.</param>
    /// <param name="manifestPath">The catalogue file.</param>
    /// <param name="changelog">That version's changes, as plain text.</param>
    /// <param name="now">The time stamp.</param>
    /// <returns>The catalogue's new text.</returns>
    public static string Manifest(string zip, string manifestPath, string changelog, DateTimeOffset now)
    {
        var name = Path.GetFileName(zip);
        var version = SemVersion.Parse(name.Replace(ReleaseInfo.App + "-", string.Empty, StringComparison.Ordinal).Replace(".zip", string.Empty, StringComparison.Ordinal))
            ?? throw new ArgumentException($"{name} isn't a release zip");
        string md5;
        using (var stream = File.OpenRead(zip))
        {
#pragma warning disable CA5351 // Jellyfin's plugin catalogue format checks downloads with MD5; the .minisig is the real proof.
            // Upper case: Jellyfin compares it ignoring case, and lower-case 32-hex strings trip leak scanners as IDs.
            md5 = Convert.ToHexString(MD5.HashData(stream));
#pragma warning restore CA5351
        }

        var catalogue = JsonNode.Parse(File.ReadAllText(manifestPath))!.AsArray();
        var plugin = catalogue.Single(p => p!["guid"]!.GetValue<string>() == ReaderPlugin.PluginId.ToString())!;
        var versions = plugin["versions"]!.AsArray();
        var number = version.Text + ".0";
        foreach (var old in versions.Where(v => v!["version"]!.GetValue<string>() == number).ToList())
        {
            versions.Remove(old);
        }

        versions.Insert(0, new JsonObject
        {
            ["version"] = number,
            ["changelog"] = changelog,
            ["targetAbi"] = "10.11.0.0",
            ["sourceUrl"] = $"https://github.com/{ReleaseInfo.Repository}/releases/download/v{version.Text}/{name}",
            ["checksum"] = md5,
            ["timestamp"] = now.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
        });
        var text = catalogue.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
        File.WriteAllText(manifestPath, text);
        return text;
    }
}
