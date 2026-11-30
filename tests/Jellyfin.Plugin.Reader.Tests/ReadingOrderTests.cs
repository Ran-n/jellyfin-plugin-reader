// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:19.232243
//+ Revised: 	2026/11/30 08:15:19.232243
// ------------------------------------------------------------------------------

using System;
using System.Linq;
using Jellyfin.Plugin.Reader.Library;
using Jellyfin.Plugin.Reader.Model;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

public class ReadingOrderTests
{
    private static ReaderEntry Item(string name, string? series = null, int? number = null, int? volume = null, string ext = "cbz") =>
        new(Guid.NewGuid(), name, series, volume, number, name, $"/books/{name}.{ext}");

    [Fact]
    public void SortsByVolumeThenNumberThenNaturalName()
    {
        var c10 = Item("Chapter 10", "S", 10);
        var c2 = Item("Chapter 2", "S", 2);
        var v2c1 = Item("Vol 2 Chapter 1", "S", 1, 2);
        var extraB = Item("Extra 10", "S");
        var extraA = Item("Extra 9", "S");

        var sorted = ReadingOrder.Sort([extraB, v2c1, c10, extraA, c2]);

        Assert.Equal([c2, c10, extraA, extraB, v2c1], sorted);
    }

    [Fact]
    public void GroupsSeriesCaseInsensitivelyAndKeepsStandaloneBooksApart()
    {
        var a = Item("One Piece - Chapter 0001", "One Piece", 1);
        var b = Item("One Piece - Chapter 0002", " one piece ", 2);
        var lonely1 = Item("Dune", ext: "epub");
        var lonely2 = Item("Anathem", ext: "epub");

        var groups = ReadingOrder.GroupSeries([b, lonely1, a, lonely2]);

        Assert.Equal(["Anathem", "Dune", "One Piece"], groups.Select(g => ReadingOrder.DisplayName(g[0])));
        Assert.Equal([a, b], groups[2]);
        Assert.True(ReadingOrder.IsStandalone(groups[0][0]));
    }

    [Fact]
    public void NextIsTheFollowingItemOrNull()
    {
        var a = Item("1", "S", 1);
        var b = Item("2", "S", 2);
        var series = ReadingOrder.Sort([b, a]);

        Assert.Equal(b, ReadingOrder.Next(series, a.Id));
        Assert.Null(ReadingOrder.Next(series, b.Id));
        Assert.Null(ReadingOrder.Next(series, Guid.NewGuid()));
    }

    [Theory]
    [InlineData("x.CBZ", "cbz", true)]
    [InlineData("x.epub", "epub", false)]
    [InlineData("x.cbr", "cbr", false)]
    public void FormatAndStreamable(string file, string format, bool streamable)
    {
        var entry = new ReaderEntry(Guid.NewGuid(), "x", null, null, null, "x", "/b/" + file);
        Assert.Equal(format, entry.Format);
        Assert.Equal(streamable, entry.Streamable);
    }
}
