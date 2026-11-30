/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:30.113312
+ Revised: 	2026/11/30 22:11:30.113312
*/

using System;
using Jellyfin.Plugin.Reader.Sign;
using Jellyfin.Plugin.Reader.Update;

try
{
    Console.Out.Write(SignTool.Run(args, Console.In, ReleaseInfo.Current));
    return 0;
}
catch (ToolException error)
{
    Console.Error.WriteLine("jellyfin-plugin-reader-sign: " + error.Message);
    return 1;
}
