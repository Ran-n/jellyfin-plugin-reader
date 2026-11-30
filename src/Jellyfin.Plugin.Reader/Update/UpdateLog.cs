/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:27.136216
+ Revised: 	2026/11/30 22:11:27.136216
*/

using System;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>The updater's log lines: info for what happened, warning for a failed check, error for a refused or failed install.</summary>
internal static partial class UpdateLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Reader update check: {Kind} {Version}")]
    public static partial void Checked(ILogger logger, UpdateKind kind, string? version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reader update check failed: {Reasons}")]
    public static partial void CheckFailed(ILogger logger, string reasons);

    [LoggerMessage(Level = LogLevel.Information, Message = "Downloading the Reader plugin {Version}")]
    public static partial void Downloading(ILogger logger, string? version);

    [LoggerMessage(Level = LogLevel.Information, Message = "Installed the Reader plugin {Version} in {Folder}; it starts when Jellyfin restarts")]
    public static partial void Installed(ILogger logger, string? version, string folder);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reader update refused: {Reason}")]
    public static partial void Refused(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Error, Message = "Reader update install failed")]
    public static partial void InstallFailed(ILogger logger, Exception error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Couldn't remove old Reader update downloads")]
    public static partial void SweepFailed(ILogger logger, Exception error);
}
