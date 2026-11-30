/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:30.224919
+ Revised: 	2026/11/30 22:11:30.224919
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jellyfin.Plugin.Reader.Update;
using Jellyfin.Plugin.Reader.Update.Signature;

namespace Jellyfin.Plugin.Reader.Sign;

/// <summary>
/// jellyfin-plugin-reader-sign: release keys and signatures. Shares the updater's own signature and
/// naming code, so what it writes is exactly what the plugin checks. The secret key is one line of
/// hex; it is never printed, and "-" reads it from a hidden prompt or a pipe.
/// </summary>
public static class SignTool
{
    /// <summary>The help text.</summary>
    public const string Usage = """
        jellyfin-plugin-reader-sign — release keys and signatures for jellyfin-plugin-reader

          jellyfin-plugin-reader-sign keygen <secret-file>          make a new key (never overwrites); prints its public key
          jellyfin-plugin-reader-sign public <secret-file>          print the public key (hex, then minisign's form)
          jellyfin-plugin-reader-sign sign <secret-file> <file>...  write <file>.minisig next to each release file
          jellyfin-plugin-reader-sign verify <file>...              check each file against the keys built into the plugin
          jellyfin-plugin-reader-sign keys                          print the built-in keys, signing key first

        <secret-file> may be `-`: a hidden prompt in a terminal, otherwise standard input.
        """;

    /// <summary>Runs one command.</summary>
    /// <param name="arguments">The command line.</param>
    /// <param name="input">Standard input, for a piped key.</param>
    /// <param name="version">The version files are signed as.</param>
    /// <returns>What to print.</returns>
    public static string Run(IReadOnlyList<string> arguments, TextReader input, Version version)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        string Secret() => arguments.Count > 1 ? arguments[1] : throw new ToolException("no secret file given\n\n" + Usage);
        IReadOnlyList<string> Files(int from) =>
            arguments.Count > from ? arguments.Skip(from).ToArray() : throw new ToolException("no files given\n\n" + Usage);
        return (arguments.Count > 0 ? arguments[0] : null) switch
        {
            "keygen" => KeyFiles.Keygen(Secret()),
            "public" => KeyFiles.Describe(KeyFiles.ReadSecret(Secret(), input).Public),
            "sign" => string.Join('\n', SignAssets(KeyFiles.ReadSecret(Secret(), input), Files(2), version)) + "\n",
            "verify" => string.Join('\n', VerifyAssets(Files(1), version, ReleaseKeys.BuiltIn)) + "\n",
            "keys" => string.Concat(ReleaseKeys.BuiltIn.Select(key => key.ToMinisign() + "\n")),
            "--help" or "-h" => Usage + "\n",
            null => throw new ToolException(Usage),
            var other => throw new ToolException($"unknown command \"{other}\"\n\n{Usage}"),
        };
    }

    /// <summary>Writes asset.minisig next to each asset, as version.</summary>
    /// <param name="key">The secret key.</param>
    /// <param name="assets">The release files.</param>
    /// <param name="version">Their version.</param>
    /// <returns>The files written.</returns>
    public static IReadOnlyList<string> SignAssets(SecretKey key, IReadOnlyList<string> assets, Version version)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(assets);
        var names = assets.Select(asset => CheckedName(asset, version)).ToArray();
        var written = new List<string>();
        for (var i = 0; i < assets.Count; i++)
        {
            var digests = Digest(assets[i]);
            var text = Minisign.Sign(key, digests.Blake2b.Span, Minisign.Statement(version.ToString(3), names[i], digests.Blake3Hex));
            var target = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(assets[i]))!, ReleaseInfo.SignatureName(names[i]));
            File.WriteAllText(target, text);
            written.Add(target);
        }

        return written;
    }

    /// <summary>Checks each asset's .minisig, as version, against keys.</summary>
    /// <param name="assets">The release files.</param>
    /// <param name="version">Their version.</param>
    /// <param name="keys">The trusted keys.</param>
    /// <returns>One line per file.</returns>
    public static IReadOnlyList<string> VerifyAssets(IReadOnlyList<string> assets, Version version, IReadOnlyList<PublicKey> keys)
    {
        ArgumentNullException.ThrowIfNull(assets);
        var lines = new List<string>();
        foreach (var asset in assets)
        {
            var name = CheckedName(asset, version);
            var signatureFile = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(asset))!, ReleaseInfo.SignatureName(name));
            string text;
            try
            {
                text = File.ReadAllText(signatureFile);
            }
            catch (IOException error)
            {
                throw new ToolException($"couldn't read {signatureFile}: {error.Message}");
            }

            var digests = Digest(asset);
            try
            {
                var signature = Minisign.Parse(text);
                var signer = Minisign.AcceptStatement(signature, keys, Minisign.Statement(version.ToString(3), name, digests.Blake3Hex));
                Minisign.AcceptFile(signature, signer, digests.Blake2b.Span);
                lines.Add($"{name}: signed by {signer.ToMinisign()}");
            }
            catch (SignatureException error)
            {
                throw new ToolException($"{name}: {error.Message}");
            }
        }

        return lines;
    }

    private static FileDigests Digest(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Hashes.Of(stream);
        }
        catch (IOException error)
        {
            throw new ToolException($"couldn't read {path}: {error.Message}");
        }
    }

    /// <summary>Refuses files that aren't this version's release files, so signing happens from the tag's checkout.</summary>
    private static string CheckedName(string asset, Version version)
    {
        var name = Path.GetFileName(asset);
        var prefix = $"{ReleaseInfo.App}-{version.ToString(3)}";
        if (!name.StartsWith(prefix + ".", StringComparison.Ordinal) && !name.StartsWith(prefix + "-", StringComparison.Ordinal))
        {
            throw new ToolException($"{name} isn't a {prefix} release file; sign from the release tag's checkout");
        }

        return name;
    }
}
