/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:29.673487
+ Revised: 	2026/11/30 22:11:29.673487
*/

using System;
using System.IO;
using System.Text.Json;
using Jellyfin.Plugin.Reader.Release;

try
{
    Console.Out.Write(ReleaseTool.Run(args));
    return 0;
}
catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or JsonException or InvalidOperationException)
{
    Console.Error.WriteLine("jellyfin-plugin-reader-release: " + error.Message);
    return 1;
}
