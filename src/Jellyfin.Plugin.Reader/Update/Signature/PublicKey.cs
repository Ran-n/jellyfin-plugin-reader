/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:21.568870
+ Revised: 	2026/11/30 22:11:21.568870
*/

using System;
using System.Linq;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace Jellyfin.Plugin.Reader.Update.Signature;

/// <summary>A release public key (Ed25519, 32 bytes).</summary>
public sealed class PublicKey : IEquatable<PublicKey>
{
    private readonly byte[] _bytes;

    private PublicKey(byte[] bytes)
    {
        _bytes = bytes;
    }

    /// <summary>Gets the key ID: the first 8 bytes of the BLAKE3 hash of the key, so it needs no storing.</summary>
    public ReadOnlyMemory<byte> Id => Hashes.Blake3(_bytes).AsMemory(0, 8);

    /// <summary>Reads a key from 64 hex characters.</summary>
    /// <param name="hex">The key in hex.</param>
    /// <returns>The key.</returns>
    public static PublicKey FromHex(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        byte[] bytes;
        try
        {
            bytes = Convert.FromHexString(hex.Trim());
        }
        catch (FormatException)
        {
            throw new SignatureException(SignatureProblem.Unreadable, "the public key isn't hex");
        }

        return FromBytes(bytes);
    }

    /// <summary>Reads a key in minisign's form: base64 of "Ed" + key ID + key.</summary>
    /// <param name="text">The key.</param>
    /// <returns>The key.</returns>
    public static PublicKey FromMinisign(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        byte[] raw;
        try
        {
            raw = Convert.FromBase64String(text.Trim());
        }
        catch (FormatException)
        {
            throw new SignatureException(SignatureProblem.Unreadable, "the public key isn't base64");
        }

        if (raw.Length != 42 || raw[0] != (byte)'E' || raw[1] != (byte)'d')
        {
            throw new SignatureException(SignatureProblem.Unreadable, "it isn't a minisign Ed25519 public key");
        }

        var key = FromBytes(raw.AsSpan(10));
        if (!key.Id.Span.SequenceEqual(raw.AsSpan(2, 8)))
        {
            throw new SignatureException(SignatureProblem.Unreadable, "the public key's ID doesn't match the key");
        }

        return key;
    }

    /// <summary>A key from its 32 bytes.</summary>
    /// <param name="bytes">The key.</param>
    /// <returns>The key.</returns>
    public static PublicKey FromBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != 32)
        {
            throw new SignatureException(SignatureProblem.Unreadable, "the public key has the wrong length");
        }

        return new PublicKey(bytes.ToArray());
    }

    /// <summary>The key in hex, as the built-in list holds it.</summary>
    /// <returns>Lowercase hex.</returns>
    public string ToHex() => Convert.ToHexStringLower(_bytes);

    /// <summary>The key in minisign's form (56 characters, starts "RW").</summary>
    /// <returns>Base64 text.</returns>
    public string ToMinisign() => Convert.ToBase64String([(byte)'E', (byte)'d', .. Id.Span, .. _bytes]);

    /// <summary>Whether signature is this key's Ed25519 signature of message.</summary>
    /// <param name="message">The signed bytes.</param>
    /// <param name="signature">The 64-byte signature.</param>
    /// <returns>True when it holds.</returns>
    public bool Verifies(ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature)
    {
        if (signature.Length != 64)
        {
            return false;
        }

        var verifier = new Ed25519Signer();
        verifier.Init(false, new Ed25519PublicKeyParameters(_bytes));
        verifier.BlockUpdate(message);
        return verifier.VerifySignature(signature.ToArray());
    }

    /// <inheritdoc />
    public bool Equals(PublicKey? other) => other is not null && _bytes.SequenceEqual(other._bytes);

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PublicKey);

    /// <inheritdoc />
    public override int GetHashCode() => BitConverter.ToInt32(_bytes, 0);

    /// <inheritdoc />
    public override string ToString() => ToMinisign();
}
