/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:21.059949
+ Revised: 	2026/11/30 22:11:21.059949
*/

using System;
using System.IO;
using Org.BouncyCastle.Crypto.Digests;

namespace Jellyfin.Plugin.Reader.Update.Signature;

/// <summary>A file's BLAKE3 hash (lowercase hex, for the .b3 file and the statement) and its BLAKE2b-512 hash (what the file signature covers).</summary>
/// <param name="Blake3Hex">The BLAKE3 hash in lowercase hex.</param>
/// <param name="Blake2b">The 64-byte BLAKE2b-512 hash.</param>
public sealed record FileDigests(string Blake3Hex, ReadOnlyMemory<byte> Blake2b);

/// <summary>Both hashes in one pass.</summary>
public sealed class Hashes
{
    private readonly Blake3Digest _blake3 = new(256);
    private readonly Blake2bDigest _blake2b = new(512);

    /// <summary>Hashes a whole stream.</summary>
    /// <param name="stream">The data.</param>
    /// <returns>Both hashes.</returns>
    public static FileDigests Of(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        var hashes = new Hashes();
        var buffer = new byte[64 * 1024];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            hashes.Add(buffer.AsSpan(0, read));
        }

        return hashes.Finish();
    }

    /// <summary>Hashes bytes in memory.</summary>
    /// <param name="data">The data.</param>
    /// <returns>Both hashes.</returns>
    public static FileDigests Of(ReadOnlySpan<byte> data)
    {
        var hashes = new Hashes();
        hashes.Add(data);
        return hashes.Finish();
    }

    /// <summary>BLAKE3 of bytes in memory.</summary>
    /// <param name="data">The data.</param>
    /// <returns>The 32-byte hash.</returns>
    public static byte[] Blake3(ReadOnlySpan<byte> data)
    {
        var digest = new Blake3Digest(256);
        digest.BlockUpdate(data);
        var hash = new byte[32];
        digest.DoFinal(hash, 0);
        return hash;
    }

    /// <summary>Adds the next part of the data.</summary>
    /// <param name="data">The bytes.</param>
    public void Add(ReadOnlySpan<byte> data)
    {
        _blake3.BlockUpdate(data);
        _blake2b.BlockUpdate(data);
    }

    /// <summary>Both hashes of everything added.</summary>
    /// <returns>The hashes.</returns>
    public FileDigests Finish()
    {
        var blake3 = new byte[32];
        _blake3.DoFinal(blake3, 0);
        var blake2b = new byte[64];
        _blake2b.DoFinal(blake2b, 0);
        return new FileDigests(Convert.ToHexStringLower(blake3), blake2b);
    }
}
