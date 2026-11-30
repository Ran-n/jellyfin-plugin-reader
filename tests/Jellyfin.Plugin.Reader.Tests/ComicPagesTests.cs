// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:18.231029
//+ Revised: 	2026/11/30 08:15:18.231029
// ------------------------------------------------------------------------------

using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using Jellyfin.Plugin.Reader.Library;
using Jellyfin.Plugin.Reader.Pages;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

public sealed class ComicPagesTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), "reader-test-" + Guid.NewGuid().ToString("N") + ".cbz");

    public ComicPagesTests()
    {
        using var archive = ZipFile.Open(_path, ZipArchiveMode.Create);
        Add(archive, "ComicInfo.xml", "<ComicInfo/>");
        Add(archive, "__MACOSX/._p1.jpg", "junk");
        Add(archive, "p10.jpg", "ten");
        Add(archive, "p2.PNG", "two");
        Add(archive, "p1.jpg", "one");
        Add(archive, "empty.jpg", string.Empty);
        archive.CreateEntry("folder/");
    }

    public void Dispose() => File.Delete(_path);

    [Fact]
    public void CountsOnlyImages() => Assert.Equal(3, ComicPages.Count(_path));

    [Theory]
    [InlineData(0, "one", "image/jpeg")]
    [InlineData(1, "two", "image/png")]
    [InlineData(2, "ten", "image/jpeg")]
    public void ReadsPagesInNaturalOrder(int index, string text, string type)
    {
        var page = ComicPages.Read(_path, index);
        Assert.NotNull(page);
        Assert.Equal(text, Encoding.UTF8.GetString(page.Value.Data));
        Assert.Equal(type, page.Value.ContentType);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void OutOfRangeIsNull(int index) => Assert.Null(ComicPages.Read(_path, index));

    [Fact]
    public void UnknownTypeIsOctetStream() => Assert.Equal("application/octet-stream", ComicPages.ContentType("a.txt"));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(55.555, 5556)]
    [InlineData(120, 10000)]
    [InlineData(-5, 0)]
    public void ProgressRoundTrips(double percent, long ticks)
    {
        Assert.Equal(ticks, ProgressTicks.FromPercent(percent));
        Assert.Equal(Math.Clamp(Math.Round(percent, 2), 0, 100), ProgressTicks.ToPercent(ticks));
    }

    private static void Add(ZipArchive archive, string name, string text)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());
        writer.Write(text);
    }
}
