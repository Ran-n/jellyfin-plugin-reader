/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:18.977968
+ Revised: 	2026/11/30 22:11:18.977968
*/

using Jellyfin.Plugin.Reader.Api;
using Jellyfin.Plugin.Reader.Library;
using Jellyfin.Plugin.Reader.Update;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Reader;

/// <summary>
/// Registers the plugin's services.
/// </summary>
public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    /// <inheritdoc />
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<CredentialCache>();
        serviceCollection.AddScoped<ReaderAuthenticator>();
        serviceCollection.AddScoped<BookLibrary>();
        serviceCollection.AddSingleton<UpdateService>();
    }
}
