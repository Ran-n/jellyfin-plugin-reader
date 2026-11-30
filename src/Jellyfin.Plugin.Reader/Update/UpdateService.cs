/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:27.646382
+ Revised: 	2026/11/30 22:11:27.646382
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Reader.Configuration;
using Jellyfin.Plugin.Reader.Update.Signature;
using MediaBrowser.Common;
using MediaBrowser.Common.Configuration;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>When to check, what was found, and the install; one check or download at a time.</summary>
public sealed class UpdateService : IDisposable
{
    private static readonly TimeSpan _afterSuccess = TimeSpan.FromHours(24);
    private static readonly TimeSpan _afterFailure = TimeSpan.FromHours(1);
    private readonly Func<IReadOnlyList<IReleaseSource>> _sources;
    private readonly Func<UpdateDownload> _download;
    private readonly string _pluginsPath;
    private readonly string _downloads;
    private readonly Action _restartNeeded;
    private readonly Func<PluginConfiguration> _config;
    private readonly Action _save;
    private readonly ILogger _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private UpdateStatus? _status;
    private UpdateStatus? _offer;
    private DateTimeOffset? _checkedAt;
    private DateTimeOffset? _failedAt;
    private string? _installed;
    private bool _busy;

    /// <summary>Initializes a new instance of the <see cref="UpdateService"/> class.</summary>
    /// <param name="httpFactory">HTTP clients.</param>
    /// <param name="paths">Server paths.</param>
    /// <param name="host">The server, told when a restart is needed.</param>
    /// <param name="logger">The update log.</param>
    public UpdateService(IHttpClientFactory httpFactory, IApplicationPaths paths, IApplicationHost host, ILogger<UpdateService> logger)
        : this(
            () => ForgeSource.Both(new UpdateHttp(httpFactory.CreateClient(ReleaseInfo.App))),
            () => new UpdateDownload(new UpdateHttp(httpFactory.CreateClient(ReleaseInfo.App)), ReleaseKeys.BuiltIn),
            paths?.PluginsPath ?? throw new ArgumentNullException(nameof(paths)),
            Path.Combine(paths.CachePath, ReleaseInfo.App + "-updates"),
            () => host.NotifyPendingRestart(),
            new PluginSettings(() => ReaderPlugin.Instance?.Configuration ?? new PluginConfiguration(), () => ReaderPlugin.Instance?.SaveConfiguration()),
            logger)
    {
    }

    internal UpdateService(
        Func<IReadOnlyList<IReleaseSource>> sources,
        Func<UpdateDownload> download,
        string pluginsPath,
        string downloads,
        Action restartNeeded,
        PluginSettings settings,
        ILogger logger)
    {
        _sources = sources;
        _download = download;
        _pluginsPath = pluginsPath;
        _downloads = downloads;
        _restartNeeded = restartNeeded;
        _config = settings.Read;
        _save = settings.Save;
        _logger = logger;
    }

    /// <summary>The state for the settings page.</summary>
    /// <returns>The state.</returns>
    public UpdateState State()
    {
        var config = _config();
        return new UpdateState(
            ReleaseInfo.Current.ToString(3),
            UpdateStatusText.For(_status, _checkedAt, _installed, _busy),
            _offer?.Version,
            config.SkippedVersion.Length > 0 ? config.SkippedVersion : null,
            _busy,
            config.CheckForUpdatesAutomatically);
    }

    /// <summary>Checks when the schedule says so (24 h after a success, 1 h after a failure).</summary>
    /// <param name="cancel">Stops the check.</param>
    /// <returns>A task.</returns>
    public Task CheckIfDueAsync(CancellationToken cancel)
    {
        var config = _config();
        var now = DateTimeOffset.UtcNow;
        var last = DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(config.LastUpdateCheck, 0, now.ToUnixTimeSeconds())); // clock set back: one interval at most
        var due = config.CheckForUpdatesAutomatically && _installed is null
            && (_failedAt is null || now - _failedAt >= _afterFailure)
            && now - last >= _afterSuccess;
        return due ? CheckAsync(cancel) : Task.CompletedTask;
    }

    /// <summary>Asks GitHub and GitLab now.</summary>
    /// <param name="cancel">Stops the check.</param>
    /// <returns>A task.</returns>
    public async Task CheckAsync(CancellationToken cancel)
    {
        if (!await _gate.WaitAsync(0, cancel).ConfigureAwait(false))
        {
            return;
        }

        _busy = true;
        try
        {
            var skipped = _config().SkippedVersion;
            var status = await UpdateCheck.RunAsync(_sources(), SemVersion.From(ReleaseInfo.Current), skipped.Length > 0 ? skipped : null, cancel).ConfigureAwait(false);
            Checked(status);
        }
        finally
        {
            _busy = false;
            _gate.Release();
        }
    }

    /// <summary>Downloads and installs the offered version; Jellyfin starts it at its next restart.</summary>
    /// <param name="cancel">Stops the download (the file is deleted).</param>
    /// <returns>Null when installed, else the reason shown to the admin.</returns>
    public async Task<string?> InstallAsync(CancellationToken cancel)
    {
        var offer = _offer;
        if (offer is null)
        {
            return "There is no update to install.";
        }

        if (!await _gate.WaitAsync(0, cancel).ConfigureAwait(false))
        {
            return "An update check or download is already running.";
        }

        _busy = true;
        try
        {
            return await DownloadAndInstallAsync(offer, cancel).ConfigureAwait(false);
        }
        finally
        {
            _busy = false;
            _gate.Release();
        }
    }

    /// <summary>Skips a version until a newer one comes out.</summary>
    /// <param name="version">The version.</param>
    public void Skip(string version)
    {
        if (SemVersion.Parse(version) is null)
        {
            return;
        }

        _config().SkippedVersion = version;
        _save();
        _offer = null;
        _status = new UpdateStatus(UpdateKind.Skipped, version);
        _checkedAt ??= DateTimeOffset.UtcNow;
    }

    /// <summary>Offers a skipped version again.</summary>
    public void Unskip()
    {
        _config().SkippedVersion = string.Empty;
        _save();
    }

    /// <summary>Turns the daily check on or off.</summary>
    /// <param name="on">On or off.</param>
    public void SetAutomatic(bool on)
    {
        _config().CheckForUpdatesAutomatically = on;
        _save();
    }

    /// <summary>Removes downloads an interrupted update left.</summary>
    public void Sweep()
    {
        try
        {
            UpdateInstall.Sweep(_downloads, DateTime.UtcNow);
        }
        catch (IOException error)
        {
            UpdateLog.SweepFailed(_logger, error);
        }
    }

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();

    private async Task<string?> DownloadAndInstallAsync(UpdateStatus offer, CancellationToken cancel)
    {
        Directory.CreateDirectory(_downloads);
        var path = Path.Combine(_downloads, UpdateInstall.Prefix + offer.Version + ".zip");
        UpdateLog.Downloading(_logger, offer.Version);
        try
        {
            await _download().RunAsync(offer, path, cancel).ConfigureAwait(false);
            var folder = UpdateInstall.Apply(path, _pluginsPath, SemVersion.Parse(offer.Version)!);
            _installed = offer.Version;
            _offer = null;
            _restartNeeded();
            UpdateLog.Installed(_logger, offer.Version, folder);
            return null;
        }
        catch (UpdateRefusedException error)
        {
            UpdateLog.Refused(_logger, error.Message);
            return error.Message;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            UpdateLog.InstallFailed(_logger, error);
            return $"The {ReleaseInfo.DisplayName} couldn't install itself in {_pluginsPath}: {error.Message} Download it from the release page instead: {offer.Page}";
        }
        finally
        {
            File.Delete(path);
        }
    }

    private void Checked(UpdateStatus status)
    {
        _status = status;
        _checkedAt = DateTimeOffset.UtcNow;
        if (status.Kind == UpdateKind.Failed)
        {
            _failedAt = _checkedAt;
            UpdateLog.CheckFailed(_logger, string.Join("; ", status.Reasons ?? []));
            return; // a failed check keeps an offer already known
        }

        _failedAt = null;
        _offer = status.Kind == UpdateKind.Available ? status : null;
        _config().LastUpdateCheck = _checkedAt.Value.ToUnixTimeSeconds();
        _save();
        UpdateLog.Checked(_logger, status.Kind, status.Version);
    }
}
