/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:30.003711
+ Revised: 	2026/11/30 22:11:30.003711
*/

using System;
using System.IO;
using System.Text;
using Jellyfin.Plugin.Reader.Update.Signature;

namespace Jellyfin.Plugin.Reader.Sign;

/// <summary>The release secret key's file: one line of hex, written once, read from a file, a pipe or a hidden prompt.</summary>
public static class KeyFiles
{
    /// <summary>A new key written to path, never over an existing file.</summary>
    /// <param name="path">The secret file.</param>
    /// <returns>The public key.</returns>
    public static string Keygen(string path)
    {
        var key = SecretKey.Generate();
        FileStream file;
        try
        {
            file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        }
        catch (IOException) when (File.Exists(path))
        {
            throw new ToolException($"{path} already exists; it is never overwritten");
        }

        using (file)
        using (var writer = new StreamWriter(file))
        {
            writer.Write(key.ToHex() + "\n");
            writer.Flush();
            file.Flush(true);
        }

        return Describe(key.Public);
    }

    /// <summary>Reads the secret key from a file, or with "-" from standard input.</summary>
    /// <param name="source">A path or "-".</param>
    /// <param name="input">Standard input.</param>
    /// <returns>The key.</returns>
    public static SecretKey ReadSecret(string source, TextReader input)
    {
        ArgumentNullException.ThrowIfNull(input);
        string text;
        if (source == "-")
        {
            text = Console.IsInputRedirected || input != Console.In ? input.ReadToEnd() : HiddenPrompt();
        }
        else
        {
            try
            {
                text = File.ReadAllText(source);
            }
            catch (IOException error)
            {
                throw new ToolException($"couldn't read {source}: {error.Message}");
            }
        }

        try
        {
            return SecretKey.FromHex(text);
        }
        catch (SignatureException error)
        {
            throw new ToolException("that isn't a release secret key: " + error.Message);
        }
    }

    /// <summary>A public key in hex (as the built-in list holds it), then in minisign's form.</summary>
    /// <param name="key">The key.</param>
    /// <returns>Two lines.</returns>
    public static string Describe(PublicKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return $"{key.ToHex()}\n{key.ToMinisign()}\n";
    }

    private static string HiddenPrompt()
    {
        Console.Error.Write("Release secret key: ");
        var text = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.Error.WriteLine();
                return text.ToString();
            }

            text.Append(key.KeyChar);
        }
    }
}
