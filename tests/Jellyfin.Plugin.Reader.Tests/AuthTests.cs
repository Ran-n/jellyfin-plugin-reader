// ------------------------------------------------------------------------------
//+ Authors: 	Ran# <ran.hash@proton.me>
//+ Created: 	2026/11/30 08:15:17.631453
//+ Revised: 	2026/11/30 08:15:17.631453
// ------------------------------------------------------------------------------

using System;
using System.Text;
using Jellyfin.Plugin.Reader.Api;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

public class AuthTests
{
    private static string Basic(string pair) => "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes(pair));

    [Fact]
    public void ParsesBasicCredentialsWithColonsInThePassword()
    {
        var parsed = BasicCredentials.Parse(Basic("kindle:pa:ss wörd"));
        Assert.Equal(new BasicCredentials("kindle", "pa:ss wörd"), parsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bearer abc")]
    [InlineData("Basic")]
    [InlineData("Basic !!!notbase64")]
    [InlineData("MediaBrowser Token=\"abc\"")]
    public void RejectsOtherHeaders(string? header) => Assert.Null(BasicCredentials.Parse(header));

    [Fact]
    public void RejectsMissingUserName()
    {
        Assert.Null(BasicCredentials.Parse(Basic(":password")));
        Assert.Null(BasicCredentials.Parse(Basic("nocolon")));
    }

    [Fact]
    public void CacheRemembersUntilExpiry()
    {
        var now = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var cache = new CredentialCache(() => now);
        var user = Guid.NewGuid();

        cache.Add("Basic a", user);

        Assert.Equal(user, cache.Find("Basic a"));
        Assert.Null(cache.Find("Basic b"));
        now += CredentialCache.Lifetime;
        Assert.Null(cache.Find("Basic a"));
    }

    [Fact]
    public void CacheStaysSmall()
    {
        var cache = new CredentialCache(() => DateTime.UtcNow);
        for (var i = 0; i < 300; i++)
        {
            cache.Add("Basic " + i, Guid.NewGuid());
        }

        Assert.Null(cache.Find("Basic 0"));
        Assert.NotNull(cache.Find("Basic 299"));
    }
}
