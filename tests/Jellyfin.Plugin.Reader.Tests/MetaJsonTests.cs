// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 16:53:11.118601
//+ Revised: 	2026/11/30 16:53:11.118601
// ------------------------------------------------------------------------------

using System.IO;
using System.Reflection;
using System.Text.Json;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

/// <summary>meta.json, which Jellyfin reads beside the dll, agrees with the plugin and its build.</summary>
public class MetaJsonTests
{
    private static JsonElement Meta()
    {
        var path = Path.Combine(Path.GetDirectoryName(typeof(ReaderPlugin).Assembly.Location)!, "meta.json");
        return JsonDocument.Parse(File.ReadAllText(path)).RootElement;
    }

    [Fact]
    public void ShipsBesideTheDllWithTheAssemblyVersion()
    {
        var version = typeof(ReaderPlugin).Assembly.GetName().Version!.ToString();
        Assert.Equal(version, Meta().GetProperty("version").GetString());
    }

    [Fact]
    public void NamesThePluginAndItsAssembly()
    {
        var meta = Meta();
        Assert.Equal("6f1c9b52-3d4e-4b8a-9e7f-2a5c8d0b1e34", meta.GetProperty("guid").GetString());
        Assert.Equal("Reader", meta.GetProperty("name").GetString());
        Assert.Equal(
            typeof(ReaderPlugin).Assembly.GetName().Name + ".dll",
            meta.GetProperty("assemblies")[0].GetString());
    }
}
