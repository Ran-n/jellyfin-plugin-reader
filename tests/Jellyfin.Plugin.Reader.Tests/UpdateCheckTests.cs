/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:29.095941
+ Revised: 	2026/11/30 22:11:29.095941
*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Reader.Update;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

/// <summary>Versions, both forges' answers, and what is offered.</summary>
public class UpdateCheckTests
{
    private static readonly SemVersion _current = SemVersion.Parse("0.2.0")!;

    internal sealed class FakeSource(string name, Func<ForgeRelease> answer) : IReleaseSource
    {
        public string Name { get; } = name;

        public Task<ForgeRelease> LatestAsync(CancellationToken cancel) => Task.FromResult(answer());
    }

    internal static ForgeRelease Release(string version, params string[] suffixes)
    {
        var files = (suffixes.Length > 0 ? suffixes : ["", ".b3", ".minisig"])
            .ToDictionary(s => $"jellyfin-plugin-reader-{version}.zip{s}", s => new Uri($"https://forge.example/{version}{s}"));
        return new ForgeRelease(SemVersion.Parse(version)!, new Uri($"https://forge.example/r/{version}"), files);
    }

    internal static IReleaseSource Fails(string name, string reason) => new FakeSource(name, () => throw new UpdateNetworkException(reason));

    private static Task<UpdateStatus> Check(string? skipped, params IReleaseSource[] sources) =>
        UpdateCheck.RunAsync(sources, _current, skipped, CancellationToken.None);

    [Theory]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("1.2.3-rc.1", "1.2.3-rc.1")]
    [InlineData("1.2.3+build.5", "1.2.3")]
    public void ReadsVersions(string text, string expected) => Assert.Equal(expected, SemVersion.Parse(text)!.Text);

    [Theory]
    [InlineData("1.2")]
    [InlineData("x1.2.3")]
    [InlineData("1.2.3 beta")]
    [InlineData("")]
    public void RefusesNonVersions(string text) => Assert.Null(SemVersion.Parse(text));

    [Theory]
    [InlineData("1.0.0", "1.0.1", -1)]
    [InlineData("1.10.0", "1.9.0", 1)]
    [InlineData("1.0.0-rc.1", "1.0.0", -1)]
    [InlineData("1.0.0-rc.2", "1.0.0-rc.10", -1)]
    [InlineData("1.0.0-alpha", "1.0.0-1", 1)]
    [InlineData("2.0.0", "2.0.0", 0)]
    public void OrdersVersions(string a, string b, int order) => Assert.Equal(order, SemVersion.Parse(a)!.CompareTo(SemVersion.Parse(b)));

    [Fact]
    public async Task ANewerSignedReleaseIsOffered()
    {
        var status = await Check(null, new FakeSource("GitHub", () => Release("0.3.0")), new FakeSource("GitLab", () => Release("0.3.0")));
        Assert.Equal(UpdateKind.Available, status.Kind);
        Assert.Equal("jellyfin-plugin-reader-0.3.0.zip", status.Asset!.Name);
        Assert.Equal(new Uri("https://forge.example/0.3.0.minisig"), status.Asset.SignatureUrl);
    }

    [Fact]
    public async Task OneForgeCanNotHideARelease()
    {
        var status = await Check(null, new FakeSource("GitHub", () => Release("0.2.0")), new FakeSource("GitLab", () => Release("0.4.0")));
        Assert.Equal("0.4.0", status.Version);
    }

    [Fact]
    public async Task AFailingForgeIsIgnoredWhileTheOtherAnswers() =>
        Assert.Equal(UpdateKind.Available, (await Check(null, Fails("GitHub", "the server answered 503"), new FakeSource("GitLab", () => Release("0.3.0")))).Kind);

    [Fact]
    public async Task AllFailingNamesEachReason()
    {
        var status = await Check(null, Fails("GitHub", "the request timed out"), Fails("GitLab", "the server couldn't be found"));
        Assert.Equal(UpdateKind.Failed, status.Kind);
        Assert.Equal(["GitHub: the request timed out", "GitLab: the server couldn't be found"], status.Reasons!);
    }

    [Fact]
    public async Task SameOrOlderIsUpToDate() =>
        Assert.Equal(UpdateKind.UpToDate, (await Check(null, new FakeSource("GitHub", () => Release("0.2.0")))).Kind);

    [Fact]
    public async Task PreReleasesAreOnlyForPreReleaseUsers() =>
        Assert.Equal(UpdateKind.UpToDate, (await Check(null, new FakeSource("GitHub", () => Release("0.3.0-rc.1")))).Kind);

    [Fact]
    public async Task AnUnsignedReleaseIsNeverOffered()
    {
        var status = await Check(null, new FakeSource("GitHub", () => Release("0.3.0", "", ".b3")));
        Assert.Equal(UpdateKind.NoBuild, status.Kind);
    }

    [Fact]
    public async Task SkippedUntilANewerOne()
    {
        Assert.Equal(UpdateKind.Skipped, (await Check("0.3.0", new FakeSource("GitHub", () => Release("0.3.0")))).Kind);
        Assert.Equal(UpdateKind.Available, (await Check("0.3.0", new FakeSource("GitHub", () => Release("0.3.1")))).Kind);
    }

    [Fact]
    public void ReadsGithubAndGitlabAnswers()
    {
        var github = ForgeSource.Read(
            """{"tag_name":"v0.3.0","html_url":"https://github.example/r","assets":[{"name":"a.zip","browser_download_url":"https://gh.example/a.zip"}]}""",
            ForgeSource.Github);
        var gitlab = ForgeSource.Read(
            """{"tag_name":"v0.3.0","_links":{"self":"https://gitlab.example/r"},"assets":{"links":[{"name":"a.zip","url":"https://x.example/u","direct_asset_url":"https://gl.example/a.zip"},{"name":"b.zip","url":"https://gl.example/b.zip","direct_asset_url":null}]}}""",
            ForgeSource.Gitlab);
        Assert.Equal(new Uri("https://gh.example/a.zip"), github.Files["a.zip"]);
        Assert.Equal(new Uri("https://gl.example/a.zip"), gitlab.Files["a.zip"]);
        Assert.Equal(new Uri("https://gl.example/b.zip"), gitlab.Files["b.zip"]);
        Assert.Equal("0.3.0", gitlab.Version.Text);
    }

    [Theory]
    [InlineData("""{"html_url":"https://g.example","assets":[]}""", "the answer has no tag_name")]
    [InlineData("""{"tag_name":"latest","html_url":"https://g.example","assets":[]}""", "the release tag isn't a version")]
    [InlineData("not json", "the answer wasn't readable")]
    public void NamesWhatIsWrongWithAnAnswer(string json, string reason) =>
        Assert.Equal(reason, Assert.Throws<UpdateNetworkException>(() => ForgeSource.Read(json, ForgeSource.Github)).Message);
}
