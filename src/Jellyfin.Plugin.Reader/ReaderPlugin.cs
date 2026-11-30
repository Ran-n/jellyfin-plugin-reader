/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:19.131862
+ Revised: 	2026/11/30 22:11:19.131862
*/

using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Reader.Configuration;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;

namespace Jellyfin.Plugin.Reader;

/// <summary>
/// Reader API for e-reader apps: libraries, series in reading order, next item, comic pages and progress.
/// </summary>
public class ReaderPlugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    /// <summary>The plugin's id, the same in meta.json.</summary>
    public static readonly Guid PluginId = new("6f1c9b52-3d4e-4b8a-9e7f-2a5c8d0b1e34");

    /// <summary>
    /// Initializes a new instance of the <see cref="ReaderPlugin"/> class.
    /// </summary>
    /// <param name="applicationPaths">Server paths.</param>
    /// <param name="xmlSerializer">Configuration serializer.</param>
    public ReaderPlugin(IApplicationPaths applicationPaths, IXmlSerializer xmlSerializer)
        : base(applicationPaths, xmlSerializer)
    {
        Instance = this;
    }

    /// <summary>Gets the running plugin, for its saved configuration.</summary>
    public static ReaderPlugin? Instance { get; private set; }

    /// <inheritdoc />
    public override Guid Id => PluginId;

    /// <inheritdoc />
    public override string Name => "Reader";

    /// <inheritdoc />
    public override string Description =>
        "API for e-reader apps such as KOReader: series in reading order, next item, comic page streaming and reading progress.";

    /// <inheritdoc />
    public IEnumerable<PluginPageInfo> GetPages() =>
    [
        new PluginPageInfo
        {
            Name = Name,
            EmbeddedResourcePath = GetType().Namespace + ".Configuration.configPage.html",
        },
    ];
}
