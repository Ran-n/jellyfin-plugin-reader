/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:29.457520
+ Revised: 	2026/11/30 22:11:29.457520
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Reader.Configuration;
using Jellyfin.Plugin.Reader.Update;
using Jellyfin.Plugin.Reader.Update.Signature;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.Reader.Tests;

/// <summary>When the updater checks, what it says, skipping, and a refused install.</summary>
public sealed class UpdateServiceTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("reader-service-").FullName;
    private readonly PluginConfiguration _config = new();
    private readonly Queue<Func<ForgeRelease>> _answers = new();
    private int _asked;
    private int _restarts;

    public void Dispose() => Directory.Delete(_folder, true);

    private UpdateService Service() => new(
        () =>
        {
            _asked++;
            var answer = _answers.Count > 0 ? _answers.Dequeue() : () => throw new UpdateNetworkException("the request timed out");
            return [new UpdateCheckTests.FakeSource("GitHub", answer)];
        },
        () => new UpdateDownload(new UpdateHttp(new HttpClient(new UpdateDownloadTests.FakeForge([]))), [SecretKey.Generate().Public]),
        _folder,
        Path.Combine(_folder, "downloads"),
        () => _restarts++,
        new PluginSettings(() => _config, () => { }),
        NullLogger.Instance);

    [Fact]
    public async Task AnOfferIsShownAndTheTimeKept()
    {
        _answers.Enqueue(() => UpdateCheckTests.Release("9.0.0"));
        using var service = Service();
        await service.CheckAsync(CancellationToken.None);
        var state = service.State();
        Assert.Equal("9.0.0", state.Offer);
        Assert.StartsWith("Reader plugin 9.0.0 is available (checked ", state.Status, StringComparison.Ordinal);
        Assert.True(_config.LastUpdateCheck > 0);
    }

    [Fact]
    public async Task AFailedCheckKeepsTheOfferAndTheTime()
    {
        _answers.Enqueue(() => UpdateCheckTests.Release("9.0.0"));
        using var service = Service();
        await service.CheckAsync(CancellationToken.None);
        var kept = _config.LastUpdateCheck;
        await service.CheckAsync(CancellationToken.None);
        Assert.Equal("9.0.0", service.State().Offer);
        Assert.Equal(kept, _config.LastUpdateCheck);
        Assert.Equal("Couldn't check for updates: GitHub: the request timed out.", service.State().Status);
    }

    [Fact]
    public async Task ChecksWaitADayAfterSuccessAndAnHourAfterFailure()
    {
        _answers.Enqueue(() => UpdateCheckTests.Release("0.0.1"));
        using var service = Service();
        await service.CheckIfDueAsync(CancellationToken.None);
        await service.CheckIfDueAsync(CancellationToken.None);
        Assert.Equal(1, _asked);
        _config.LastUpdateCheck = DateTimeOffset.UtcNow.AddDays(-2).ToUnixTimeSeconds();
        await service.CheckIfDueAsync(CancellationToken.None); // fails (no answer)
        await service.CheckIfDueAsync(CancellationToken.None); // within the hour: not asked
        Assert.Equal(2, _asked);
    }

    [Fact]
    public async Task TurnedOffMeansNoAutomaticCheck()
    {
        using var service = Service();
        service.SetAutomatic(false);
        await service.CheckIfDueAsync(CancellationToken.None);
        Assert.Equal(0, _asked);
        Assert.False(service.State().CheckAutomatically);
    }

    [Fact]
    public async Task SkipAndStopSkipping()
    {
        _answers.Enqueue(() => UpdateCheckTests.Release("9.0.0"));
        _answers.Enqueue(() => UpdateCheckTests.Release("9.0.0"));
        using var service = Service();
        await service.CheckAsync(CancellationToken.None);
        service.Skip("9.0.0");
        Assert.Null(service.State().Offer);
        Assert.Equal("9.0.0", service.State().Skipped);
        Assert.StartsWith("Reader plugin 9.0.0 is available; you chose to skip it", service.State().Status, StringComparison.Ordinal);
        service.Unskip();
        await service.CheckAsync(CancellationToken.None);
        Assert.Equal("9.0.0", service.State().Offer);
    }

    [Fact]
    public async Task ARefusedDownloadIsNamedAndNothingRestarts()
    {
        _answers.Enqueue(() => UpdateCheckTests.Release("9.0.0"));
        using var service = Service();
        Assert.Equal("There is no update to install.", await service.InstallAsync(CancellationToken.None));
        await service.CheckAsync(CancellationToken.None);
        var reason = await service.InstallAsync(CancellationToken.None);
        Assert.StartsWith("Reader plugin 9.0.0 couldn't be downloaded: the server answered 404", reason, StringComparison.Ordinal);
        Assert.Equal(0, _restarts);
        Assert.Empty(Directory.GetFiles(Path.Combine(_folder, "downloads")));
    }
}
