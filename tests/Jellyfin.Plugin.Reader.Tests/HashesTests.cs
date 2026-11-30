/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:28.625705
+ Revised: 	2026/11/30 22:11:28.625705
*/

using System;
using System.IO;
using System.Linq;
using System.Text;
using Jellyfin.Plugin.Reader.Update.Signature;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

/// <summary>Reference vectors pin both hashes; streaming equals hashing in memory.</summary>
public class HashesTests
{
    [Fact]
    public void Blake3OfNothing() =>
        Assert.Equal("af1349b9f5f9a1a6a0404dea36dcc9499bcb25c9adc112b7cc9a93cae41f3262", Hashes.Of(ReadOnlySpan<byte>.Empty).Blake3Hex);

    [Fact]
    public void Blake2b512OfAbc() =>
        Assert.Equal(
            "ba80a53f981c4d0d6a2797b69f12f6e94c212f14685ac4b74b12bb6fdbffa2d17d87c5392aab792dc252d5de4533cc9518d38aa8dbf1925ab92386edd4009923",
            Convert.ToHexStringLower(Hashes.Of(Encoding.ASCII.GetBytes("abc")).Blake2b.Span));

    [Fact]
    public void StreamingEqualsInMemory()
    {
        var data = Enumerable.Range(0, 200_000).Select(i => (byte)(i * 7)).ToArray();
        using var stream = new MemoryStream(data);
        var streamed = Hashes.Of(stream);
        var whole = Hashes.Of(data.AsSpan());
        Assert.Equal(whole.Blake3Hex, streamed.Blake3Hex);
        Assert.True(whole.Blake2b.Span.SequenceEqual(streamed.Blake2b.Span));
    }
}
