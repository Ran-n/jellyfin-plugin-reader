/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:28.989355
+ Revised: 	2026/11/30 22:38:10.353912
*/

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Jellyfin.Plugin.Reader.Release;
using Jellyfin.Plugin.Reader.Sign;
using Jellyfin.Plugin.Reader.Update;
using Jellyfin.Plugin.Reader.Update.Signature;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

/// <summary>The signing tool and the release tool.</summary>
public sealed class ReleaseToolsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("reader-tools-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private static string Repo([System.Runtime.CompilerServices.CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    [Fact]
    public void KeygenNeverOverwrites()
    {
        var path = Path.Combine(_folder, "release.key");
        var printed = KeyFiles.Keygen(path);
        Assert.Equal(64, File.ReadAllText(path).Trim().Length);
        Assert.Equal(printed, SignTool.Run(["public", path], new StringReader(string.Empty), ReleaseInfo.Current));
        Assert.Contains("never overwritten", Assert.Throws<ToolException>(() => KeyFiles.Keygen(path)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void APipedKeySignsAndVerifies()
    {
        var key = SecretKey.Generate();
        var asset = Path.Combine(_folder, ReleaseInfo.AssetName(ReleaseInfo.Current));
        File.WriteAllText(asset, "zip");
        SignTool.Run(["sign", "-", asset], new StringReader(key.ToHex() + "\r\n"), ReleaseInfo.Current);
        Assert.StartsWith(Path.GetFileName(asset) + ": signed by RW", SignTool.VerifyAssets([asset], ReleaseInfo.Current, [key.Public])[0], StringComparison.Ordinal);
        File.WriteAllText(asset, "other");
        Assert.Throws<ToolException>(() => SignTool.VerifyAssets([asset], ReleaseInfo.Current, [key.Public]));
    }

    [Fact]
    public void OnlyThisVersionsFilesAreSigned()
    {
        var other = Path.Combine(_folder, "jellyfin-plugin-reader-0.0.1.zip");
        File.WriteAllText(other, "x");
        Assert.Contains("sign from the release tag's checkout", Assert.Throws<ToolException>(() => SignTool.SignAssets(SecretKey.Generate(), [other], ReleaseInfo.Current)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ABadSecretIsNamed() =>
        Assert.Contains("isn't a release secret key", Assert.Throws<ToolException>(() => KeyFiles.ReadSecret("-", new StringReader("zz"))).Message, StringComparison.Ordinal);

    [Fact]
    public void TheReadmePublishesTheBuiltInKeys()
    {
        var readme = File.ReadAllText(Path.Combine(Repo(), "README.md"));
        var published = Regex.Matches(readme, @"\bRW[A-Za-z0-9+/]{54}\b").Select(m => m.Value).ToArray();
        Assert.Equal(ReleaseKeys.BuiltIn.Select(k => k.ToMinisign()).ToArray(), published);
    }

    [Fact]
    public void TheZipHoldsTheAssembliesAndMetaAndIsTheSameEachTime()
    {
        var build = Path.GetDirectoryName(typeof(ReaderPlugin).Assembly.Location)!;
        var first = ReleaseTool.Zip(build, Path.Combine(_folder, "a"), ReleaseInfo.Current);
        var second = ReleaseTool.Zip(build, Path.Combine(_folder, "b"), ReleaseInfo.Current);
        Assert.Equal(File.ReadAllBytes(first[0]), File.ReadAllBytes(second[0]));
        using var archive = ZipFile.OpenRead(first[0]);
        Assert.Equal(["BouncyCastle.Cryptography.dll", "Jellyfin.Plugin.Reader.dll", "meta.json"], archive.Entries.Select(e => e.FullName).ToArray());
        using var zip = File.OpenRead(first[0]);
        Assert.Equal($"{Hashes.Of(zip).Blake3Hex}  {Path.GetFileName(first[0])}\n", File.ReadAllText(first[1]));
    }

    [Fact]
    public void ABuildLackingAnAssemblyLeavesNoZip()
    {
        var build = Path.Combine(_folder, "build");
        Directory.CreateDirectory(build);
        var source = Path.GetDirectoryName(typeof(ReaderPlugin).Assembly.Location)!;
        File.Copy(Path.Combine(source, "meta.json"), Path.Combine(build, "meta.json"));
        File.Copy(Path.Combine(source, "Jellyfin.Plugin.Reader.dll"), Path.Combine(build, "Jellyfin.Plugin.Reader.dll"));
        var error = Assert.Throws<FileNotFoundException>(() => ReleaseTool.Zip(build, Path.Combine(_folder, "out"), ReleaseInfo.Current));
        Assert.Contains("BouncyCastle.Cryptography.dll", error.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_folder, "out")));
    }

    [Fact]
    public void TheCatalogueGetsOneEntryPerVersionNewestFirst()
    {
        var manifest = Path.Combine(_folder, "manifest.json");
        var catalogue = JsonNode.Parse(File.ReadAllText(Path.Combine(Repo(), "manifest.json")))!.AsArray();
        catalogue[0]!["versions"] = new JsonArray(); // the repo's file lists the real releases
        File.WriteAllText(manifest, catalogue.ToJsonString());
        var zip = Path.Combine(_folder, "jellyfin-plugin-reader-0.3.0.zip");
        File.WriteAllText(zip, "zip");
        ReleaseTool.Manifest(zip, manifest, "first", DateTimeOffset.UnixEpoch);
        ReleaseTool.Manifest(zip, manifest, "again", DateTimeOffset.UnixEpoch);
        var versions = JsonNode.Parse(File.ReadAllText(manifest))![0]!["versions"]!.AsArray();
        Assert.Single(versions);
        Assert.Equal("0.3.0.0", versions[0]!["version"]!.GetValue<string>());
        Assert.Equal("again", versions[0]!["changelog"]!.GetValue<string>());
        Assert.Equal("https://github.com/Ran-n/jellyfin-plugin-reader/releases/download/v0.3.0/jellyfin-plugin-reader-0.3.0.zip", versions[0]!["sourceUrl"]!.GetValue<string>());
        Assert.Matches("^[0-9A-F]{32}$", versions[0]!["checksum"]!.GetValue<string>());
        var newer = Path.Combine(_folder, "jellyfin-plugin-reader-0.4.0.zip");
        File.WriteAllText(newer, "zip");
        ReleaseTool.Manifest(newer, manifest, "newer", DateTimeOffset.UnixEpoch);
        versions = JsonNode.Parse(File.ReadAllText(manifest))![0]!["versions"]!.AsArray();
        Assert.Equal(["0.4.0.0", "0.3.0.0"], versions.Select(v => v!["version"]!.GetValue<string>()).ToArray());
    }
}
