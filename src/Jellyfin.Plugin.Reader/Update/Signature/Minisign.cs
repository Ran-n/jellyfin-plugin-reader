/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:21.276871
+ Revised: 	2026/11/30 22:11:21.276871
*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Jellyfin.Plugin.Reader.Update.Signature;

/// <summary>A parsed .minisig file.</summary>
/// <param name="KeyId">The signer's key ID.</param>
/// <param name="FileSignature">Ed25519 signature over the file's BLAKE2b-512 hash.</param>
/// <param name="TrustedComment">The release statement.</param>
/// <param name="GlobalSignature">Ed25519 signature over the file signature and the trusted comment.</param>
public sealed record MinisignSignature(
    ReadOnlyMemory<byte> KeyId,
    ReadOnlyMemory<byte> FileSignature,
    string TrustedComment,
    ReadOnlyMemory<byte> GlobalSignature);

/// <summary>
/// minisign's signature format, prehashed mode only, so anyone can check a download with
/// <c>minisign -Vm &lt;file&gt; -P &lt;key&gt;</c>:
/// <code>
/// untrusted comment: signature from jellyfin-plugin-reader-sign
/// base64("ED" + key ID + Ed25519 signature over the file's BLAKE2b-512 hash)
/// trusted comment: jellyfin-plugin-reader-release-v2 version:&lt;v&gt; file:&lt;name&gt; blake3:&lt;hex&gt;
/// base64(Ed25519 signature over (first signature + trusted comment text))
/// </code>
/// </summary>
public static class Minisign
{
    /// <summary>The untrusted comment every signature carries.</summary>
    public const string UntrustedComment = "untrusted comment: signature from " + ReleaseInfo.App + "-sign";

    private const string TrustedPrefix = "trusted comment: ";
    private const string UntrustedPrefix = "untrusted comment: ";

    /// <summary>
    /// The release statement. Signing the version and name as well as the hash means a genuine older
    /// build can't be served as the offered one.
    /// </summary>
    /// <param name="version">The release version.</param>
    /// <param name="fileName">The asset's file name.</param>
    /// <param name="blake3Hex">The asset's BLAKE3 hash.</param>
    /// <returns>The one-line statement.</returns>
    public static string Statement(string version, string fileName, string blake3Hex) =>
        $"{ReleaseInfo.App}-release-v2 version:{version} file:{fileName} blake3:{blake3Hex?.ToLowerInvariant()}";

    /// <summary>Reads the four lines; "\n" or "\r\n"; the untrusted comment's text is ignored.</summary>
    /// <param name="text">The .minisig text.</param>
    /// <returns>The signature.</returns>
    public static MinisignSignature Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lines = text.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        string Line(int index, string what) =>
            index < lines.Length && lines[index].Length > 0 ? lines[index] : throw Unreadable($"the {what} line is missing");
        if (!Line(0, "untrusted comment").StartsWith(UntrustedPrefix, StringComparison.Ordinal))
        {
            throw Unreadable("it doesn't start with an untrusted comment");
        }

        var first = Decode(Line(1, "signature"));
        if (first.Length >= 2 && first[0] == (byte)'E' && first[1] == (byte)'d')
        {
            throw Unreadable("it is in minisign's legacy mode, which isn't accepted");
        }

        if (first.Length < 2 || first[0] != (byte)'E' || first[1] != (byte)'D')
        {
            throw Unreadable("the signature algorithm is unknown");
        }

        if (first.Length != 74)
        {
            throw Unreadable("the signature has the wrong length");
        }

        var comment = Line(2, "trusted comment");
        if (!comment.StartsWith(TrustedPrefix, StringComparison.Ordinal))
        {
            throw Unreadable("the trusted comment line is missing its prefix");
        }

        var global = Decode(Line(3, "global signature"));
        if (global.Length != 64)
        {
            throw Unreadable("the global signature has the wrong length");
        }

        return new MinisignSignature(first.AsMemory(2, 8), first.AsMemory(10, 64), comment[TrustedPrefix.Length..], global);
    }

    /// <summary>The four-line text for a file's BLAKE2b-512 hash and a one-line trusted comment.</summary>
    /// <param name="key">The secret key.</param>
    /// <param name="blake2b">The file's BLAKE2b-512 hash.</param>
    /// <param name="trustedComment">The statement.</param>
    /// <returns>The .minisig text.</returns>
    public static string Sign(SecretKey key, ReadOnlySpan<byte> blake2b, string trustedComment)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(trustedComment);
        if (trustedComment.Contains('\n', StringComparison.Ordinal) || trustedComment.Contains('\r', StringComparison.Ordinal))
        {
            throw new ArgumentException("the trusted comment must be one line", nameof(trustedComment));
        }

        var fileSignature = key.Sign(blake2b);
        var global = key.Sign([.. fileSignature, .. Encoding.UTF8.GetBytes(trustedComment)]);
        byte[] first = [(byte)'E', (byte)'D', .. key.Public.Id.Span, .. fileSignature];
        return $"{UntrustedComment}\n{Convert.ToBase64String(first)}\n{TrustedPrefix}{trustedComment}\n{Convert.ToBase64String(global)}\n";
    }

    /// <summary>
    /// Before a download: the global signature holds for a trusted key whose ID matches, and the trusted
    /// comment is exactly the expected statement. Returns the key that signed it.
    /// </summary>
    /// <param name="signature">The signature.</param>
    /// <param name="keys">The trusted keys.</param>
    /// <param name="expectedComment">The statement built from the offer.</param>
    /// <returns>The signer.</returns>
    public static PublicKey AcceptStatement(MinisignSignature signature, IEnumerable<PublicKey> keys, string expectedComment)
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(keys);
        byte[] message = [.. signature.FileSignature.Span, .. Encoding.UTF8.GetBytes(signature.TrustedComment)];
        var key = keys.FirstOrDefault(key =>
            key.Id.Span.SequenceEqual(signature.KeyId.Span) && key.Verifies(message, signature.GlobalSignature.Span))
            ?? throw new SignatureException(SignatureProblem.NotSigned, "it isn't signed with a trusted release key");
        if (!string.Equals(signature.TrustedComment, expectedComment, StringComparison.Ordinal))
        {
            throw new SignatureException(SignatureProblem.WrongStatement, "the signed statement is for another file or version");
        }

        return key;
    }

    /// <summary>After a download: the file signature holds for the BLAKE2b-512 hash of the bytes received.</summary>
    /// <param name="signature">The signature.</param>
    /// <param name="key">The key that signed the statement.</param>
    /// <param name="blake2b">The hash of the downloaded bytes.</param>
    public static void AcceptFile(MinisignSignature signature, PublicKey key, ReadOnlySpan<byte> blake2b)
    {
        ArgumentNullException.ThrowIfNull(signature);
        ArgumentNullException.ThrowIfNull(key);
        if (!key.Verifies(blake2b, signature.FileSignature.Span))
        {
            throw new SignatureException(SignatureProblem.NotForThisFile, "the signature isn't for these bytes");
        }
    }

    private static byte[] Decode(string line)
    {
        try
        {
            return Convert.FromBase64String(line.Trim());
        }
        catch (FormatException)
        {
            throw Unreadable("a signature line isn't base64");
        }
    }

    private static SignatureException Unreadable(string why) => new(SignatureProblem.Unreadable, why);
}
