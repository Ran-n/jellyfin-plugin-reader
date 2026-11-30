// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:18.885304
//+ Revised: 	2026/11/30 08:15:18.885304
// ------------------------------------------------------------------------------

using System.Linq;
using Jellyfin.Plugin.Reader.Library;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

public class NaturalComparerTests
{
    [Fact]
    public void NumbersCompareByValue()
    {
        string[] names = ["page10.jpg", "page2.jpg", "Page1.jpg", "page002b.jpg", "page02.jpg"];
        var sorted = names.OrderBy(n => n, NaturalComparer.Instance).ToArray();
        Assert.Equal(["Page1.jpg", "page2.jpg", "page02.jpg", "page002b.jpg", "page10.jpg"], sorted);
    }

    [Fact]
    public void NullsComeFirst()
    {
        Assert.True(NaturalComparer.Instance.Compare(null, "a") < 0);
        Assert.True(NaturalComparer.Instance.Compare("a", null) > 0);
        Assert.Equal(0, NaturalComparer.Instance.Compare(null, null));
    }

    [Fact]
    public void ShorterPrefixComesFirst()
    {
        Assert.True(NaturalComparer.Instance.Compare("abc", "abcd") < 0);
        Assert.Equal(0, NaturalComparer.Instance.Compare("ABC", "abc"));
    }
}
