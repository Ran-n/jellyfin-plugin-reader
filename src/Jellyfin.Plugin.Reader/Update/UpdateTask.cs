/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:28.314745
+ Revised: 	2026/11/30 22:11:28.314745
*/

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaBrowser.Model.Tasks;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>
/// Dashboard › Scheduled Tasks › "Check for Reader plugin updates": runs at start-up and every hour, and
/// checks only when the update schedule says so (a day after a success, an hour after a failure).
/// </summary>
public class UpdateTask : IScheduledTask
{
    private readonly UpdateService _updates;

    /// <summary>Initializes a new instance of the <see cref="UpdateTask"/> class.</summary>
    /// <param name="updates">The updater.</param>
    public UpdateTask(UpdateService updates)
    {
        _updates = updates;
    }

    /// <inheritdoc />
    public string Name => "Check for Reader plugin updates";

    /// <inheritdoc />
    public string Key => "ReaderPluginUpdateCheck";

    /// <inheritdoc />
    public string Description => "Asks GitHub and GitLab once a day for a newer Reader plugin. Installing it is done from the plugin's settings page.";

    /// <inheritdoc />
    public string Category => "Reader";

    /// <inheritdoc />
    public async Task ExecuteAsync(IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(progress);
        _updates.Sweep();
        await _updates.CheckIfDueAsync(cancellationToken).ConfigureAwait(false);
        progress.Report(100);
    }

    /// <inheritdoc />
    public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() =>
    [
        new TaskTriggerInfo { Type = TaskTriggerInfoType.StartupTrigger },
        new TaskTriggerInfo { Type = TaskTriggerInfoType.IntervalTrigger, IntervalTicks = TimeSpan.FromHours(1).Ticks },
    ];
}
