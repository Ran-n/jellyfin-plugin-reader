/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:27.948143
+ Revised: 	2026/11/30 22:11:27.948143
*/

using System;
using Jellyfin.Plugin.Reader.Configuration;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>The updater's state as the settings page shows it.</summary>
/// <param name="Version">The running version.</param>
/// <param name="Status">The status line.</param>
/// <param name="Offer">The version offered, if any.</param>
/// <param name="Skipped">The version skipped, if any.</param>
/// <param name="Busy">Whether a check or download is running.</param>
/// <param name="CheckAutomatically">Whether checks run once a day.</param>
public sealed record UpdateState(string Version, string Status, string? Offer, string? Skipped, bool Busy, bool CheckAutomatically);

/// <summary>Where the updater reads and saves its settings (the plugin's configuration).</summary>
/// <param name="Read">Reads the configuration.</param>
/// <param name="Save">Saves it.</param>
internal sealed record PluginSettings(Func<PluginConfiguration> Read, Action Save);
