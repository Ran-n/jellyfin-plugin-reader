/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:29.334067
+ Revised: 	2026/11/30 22:11:29.334067
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Jellyfin.Plugin.Reader.Update;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

/// <summary>The install puts the zip into its own version folder and refuses anything else.</summary>
public sealed class UpdateInstallTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("reader-install-").FullName;
    private static readonly SemVersion _version = SemVersion.Parse("0.3.0")!;

    public void Dispose() => Directory.Delete(_folder, true);

    private static string Meta(string version = "0.3.0.0", string pluginId = "6f1c9b52-3d4e-4b8a-9e7f-2a5c8d0b1e34") =>
        $$"""{"guid":"{{pluginId}}","version":"{{version}}","assemblies":["Jellyfin.Plugin.Reader.dll","BouncyCastle.Cryptography.dll"]}""";

    private string Zip(Dictionary<string, string> files)
    {
        var path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".zip");
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (name, text) in files)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name).Open(), Encoding.UTF8);
            writer.Write(text);
        }

        return path;
    }

    private static Dictionary<string, string> Good() => new()
    {
        ["meta.json"] = Meta(),
        ["Jellyfin.Plugin.Reader.dll"] = "dll",
        ["BouncyCastle.Cryptography.dll"] = "bc",
    };

    private string Plugins => Directory.CreateDirectory(Path.Combine(_folder, "plugins")).FullName;

    [Fact]
    public void InstallsIntoItsOwnVersionFolder()
    {
        var folder = UpdateInstall.Apply(Zip(Good()), Plugins, _version);
        Assert.Equal(Path.Combine(Plugins, "Reader_0.3.0.0"), folder);
        Assert.Equal("dll", File.ReadAllText(Path.Combine(folder, "Jellyfin.Plugin.Reader.dll")));
        Assert.False(Directory.Exists(folder + ".new"));
    }

    [Theory]
    [InlineData("../evil.dll", "outside the plugin folder")]
    [InlineData("sub/x.dll", "outside the plugin folder")]
    public void RefusesFilesOutsideTheFolder(string name, string reason)
    {
        var files = Good();
        files[name] = "x";
        var error = Assert.Throws<InvalidDataException>(() => UpdateInstall.Apply(Zip(files), Plugins, _version));
        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetDirectories(Plugins));
    }

    [Theory]
    [InlineData("0.2.0.0", "6f1c9b52-3d4e-4b8a-9e7f-2a5c8d0b1e34", "another plugin or version")]
    [InlineData("0.3.0.0", "00000000-0000-0000-0000-000000000000", "another plugin or version")]
    public void RefusesAnotherPluginOrVersion(string version, string pluginId, string reason)
    {
        var files = Good();
        files["meta.json"] = Meta(version, pluginId);
        Assert.Contains(reason, Assert.Throws<InvalidDataException>(() => UpdateInstall.Apply(Zip(files), Plugins, _version)).Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetDirectories(Plugins));
    }

    [Fact]
    public void RefusesAMissingAssemblyOrMeta()
    {
        var noBouncyCastle = Good();
        noBouncyCastle.Remove("BouncyCastle.Cryptography.dll");
        Assert.Throws<InvalidDataException>(() => UpdateInstall.Apply(Zip(noBouncyCastle), Plugins, _version));
        var noMeta = Good();
        noMeta.Remove("meta.json");
        Assert.Throws<InvalidDataException>(() => UpdateInstall.Apply(Zip(noMeta), Plugins, _version));
    }

    [Fact]
    public void SweepRemovesOnlyOldDownloads()
    {
        var old = Path.Combine(_folder, "jellyfin-plugin-reader-update-0.2.0.zip");
        var young = Path.Combine(_folder, "jellyfin-plugin-reader-update-0.3.0.zip");
        var other = Path.Combine(_folder, "other.zip");
        foreach (var file in new[] { old, young, other })
        {
            File.WriteAllText(file, "x");
        }

        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddMinutes(-41));
        File.SetLastWriteTimeUtc(other, DateTime.UtcNow.AddDays(-1));
        UpdateInstall.Sweep(_folder, DateTime.UtcNow);
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(young) && File.Exists(other));
    }
}
