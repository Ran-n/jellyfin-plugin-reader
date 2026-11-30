/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:21.822052
+ Revised: 	2026/11/30 22:11:21.822052
*/

using System;
using System.Security.Cryptography;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;

namespace Jellyfin.Plugin.Reader.Update.Signature;

/// <summary>A release secret key: one line of hex (32 bytes), so it can live in a password manager and be piped in.</summary>
public sealed class SecretKey
{
    private readonly Ed25519PrivateKeyParameters _key;

    private SecretKey(Ed25519PrivateKeyParameters key)
    {
        _key = key;
    }

    /// <summary>Gets the matching public key.</summary>
    public PublicKey Public => PublicKey.FromBytes(_key.GeneratePublicKey().GetEncoded());

    /// <summary>A new random key.</summary>
    /// <returns>The key.</returns>
    public static SecretKey Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        try
        {
            return new SecretKey(new Ed25519PrivateKeyParameters(bytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>Reads a key from hex; whitespace around it is ignored.</summary>
    /// <param name="text">The key.</param>
    /// <returns>The key.</returns>
    public static SecretKey FromHex(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        byte[] bytes;
        try
        {
            bytes = Convert.FromHexString(text.Trim());
        }
        catch (FormatException)
        {
            throw new SignatureException(SignatureProblem.Unreadable, "not hex");
        }

        try
        {
            if (bytes.Length != 32)
            {
                throw new SignatureException(SignatureProblem.Unreadable, "wrong length");
            }

            return new SecretKey(new Ed25519PrivateKeyParameters(bytes));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    /// <summary>The key in hex, to write it to its file once.</summary>
    /// <returns>Lowercase hex.</returns>
    public string ToHex() => Convert.ToHexStringLower(_key.GetEncoded());

    /// <summary>This key's Ed25519 signature of message.</summary>
    /// <param name="message">The bytes to sign.</param>
    /// <returns>The 64-byte signature.</returns>
    public byte[] Sign(ReadOnlySpan<byte> message)
    {
        var signer = new Ed25519Signer();
        signer.Init(true, _key);
        signer.BlockUpdate(message);
        return signer.GenerateSignature();
    }
}
