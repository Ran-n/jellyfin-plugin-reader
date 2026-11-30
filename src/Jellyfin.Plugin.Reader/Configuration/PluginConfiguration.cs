/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:18.543200
+ Revised: 	2026/11/30 22:11:18.543200
*/

using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.Reader.Configuration;

/// <summary>The plugin's saved settings and the updater's state.</summary>
public class PluginConfiguration : BasePluginConfiguration
{
    /// <summary>Gets or sets a value indicating whether the plugin checks for updates once a day.</summary>
    public bool CheckForUpdatesAutomatically { get; set; } = true;

    /// <summary>Gets or sets when the last check succeeded, in seconds since 1970 (0: never).</summary>
    public long LastUpdateCheck { get; set; }

    /// <summary>Gets or sets a version the admin chose to skip, or an empty string.</summary>
    public string SkippedVersion { get; set; } = string.Empty;
}
