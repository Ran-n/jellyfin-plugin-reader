/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:29.209527
+ Revised: 	2026/11/30 22:11:29.209527
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Reader.Update;
using Jellyfin.Plugin.Reader.Update.Signature;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

/// <summary>The verified download: nothing of the zip before the statement holds; bad bytes deleted and named.</summary>
public sealed class UpdateDownloadTests : IDisposable
{
    private const string Version = "0.3.0";
    private const string Name = "jellyfin-plugin-reader-0.3.0.zip";
    private static readonly byte[] _zip = Enumerable.Range(0, 70_000).Select(i => (byte)i).ToArray();
    private readonly string _folder = Directory.CreateTempSubdirectory("reader-update-").FullName;
    private readonly SecretKey _key = SecretKey.Generate();

    public void Dispose() => Directory.Delete(_folder, true);

    internal sealed class FakeForge(Dictionary<string, byte[]> files) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var path = request.RequestUri!.AbsolutePath.TrimStart('/');
            Asked.Add(path);
            var response = files.TryGetValue(path, out var body)
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) }
                : new HttpResponseMessage(HttpStatusCode.NotFound);
            response.RequestMessage = request;
            return Task.FromResult(response);
        }
    }

    private static UpdateStatus Offer(string scheme = "https") => new(
        UpdateKind.Available,
        Version,
        new UpdateAsset(Name, new Uri($"{scheme}://forge.example/z"), new Uri("https://forge.example/b"), new Uri("https://forge.example/s")),
        new Uri("https://forge.example/r/0.3.0"));

    private (FakeForge Forge, Func<Task> Run, string Path) Setup(byte[]? served = null, SecretKey? signer = null, string version = Version, string? b3 = null)
    {
        var digests = Hashes.Of(_zip);
        var signature = Minisign.Sign(signer ?? _key, digests.Blake2b.Span, Minisign.Statement(version, Name, digests.Blake3Hex));
        var forge = new FakeForge(new Dictionary<string, byte[]>
        {
            ["z"] = served ?? _zip,
            ["b"] = Encoding.ASCII.GetBytes(b3 ?? $"{digests.Blake3Hex}  {Name}\n"),
            ["s"] = Encoding.ASCII.GetBytes(signature),
        });
        var path = System.IO.Path.Combine(_folder, "jellyfin-plugin-reader-update-0.3.0.zip");
        var download = new UpdateDownload(new UpdateHttp(new HttpClient(forge)), [_key.Public]);
        return (forge, () => download.RunAsync(Offer(), path, CancellationToken.None), path);
    }

    [Fact]
    public async Task AGenuineReleaseIsDownloaded()
    {
        var (forge, run, path) = Setup();
        await run();
        Assert.Equal(_zip, await File.ReadAllBytesAsync(path));
        Assert.Equal(["b", "s", "z"], forge.Asked);
    }

    [Fact]
    public async Task AStrangersSignatureAsksNothingOfTheZip()
    {
        var (forge, run, path) = Setup(signer: SecretKey.Generate());
        var error = await Assert.ThrowsAsync<UpdateRefusedException>(run);
        Assert.Equal("The download of Reader plugin 0.3.0 isn't signed with the Reader plugin's release key, so it wasn't installed.", error.Message);
        Assert.DoesNotContain("z", forge.Asked);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task AGenuineOlderSignatureIsRefusedBeforeTheZip()
    {
        var (forge, run, _) = Setup(version: "0.2.0");
        await Assert.ThrowsAsync<UpdateRefusedException>(run);
        Assert.DoesNotContain("z", forge.Asked);
    }

    [Fact]
    public async Task OtherBytesAreDeleted()
    {
        var served = _zip.ToArray();
        served[^1] ^= 1;
        var (_, run, path) = Setup(served);
        var error = await Assert.ThrowsAsync<UpdateRefusedException>(run);
        Assert.Equal("The download of Reader plugin 0.3.0 didn't match its checksum, so it wasn't installed.", error.Message);
        Assert.False(File.Exists(path));
    }

    [Fact]
    public async Task AnUnreadableChecksumFileIsNamed()
    {
        var (forge, run, _) = Setup(b3: "nonsense");
        var error = await Assert.ThrowsAsync<UpdateRefusedException>(run);
        Assert.Equal("Reader plugin 0.3.0 couldn't be downloaded: its checksum file isn't readable. Try again, or download it from https://forge.example/r/0.3.0", error.Message);
        Assert.DoesNotContain("z", forge.Asked);
    }

    [Fact]
    public async Task PlainHttpIsRefused()
    {
        var forge = new FakeForge([]);
        var http = new UpdateHttp(new HttpClient(forge));
        var error = await Assert.ThrowsAsync<UpdateNetworkException>(() => http.TextAsync(new Uri("http://forge.example/x"), 10, "text/plain", TimeSpan.FromSeconds(5), CancellationToken.None));
        Assert.Equal("the server didn't use HTTPS", error.Message);
        Assert.Empty(forge.Asked);
    }

    [Fact]
    public async Task TooLargeAndErrorAnswersHaveShortReasons()
    {
        var http = new UpdateHttp(new HttpClient(new FakeForge(new() { ["big"] = new byte[100] })));
        async Task<string> Reason(string path) =>
            (await Assert.ThrowsAsync<UpdateNetworkException>(() => http.TextAsync(new Uri("https://forge.example/" + path), 10, "text/plain", TimeSpan.FromSeconds(5), CancellationToken.None))).Message;
        Assert.Equal("the answer was too large", await Reason("big"));
        Assert.Equal("the server answered 404", await Reason("missing"));
    }
}
