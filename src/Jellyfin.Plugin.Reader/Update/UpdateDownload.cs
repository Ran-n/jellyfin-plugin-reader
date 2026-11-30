/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:22.354687
+ Revised: 	2026/11/30 22:11:22.354687
*/

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Reader.Update.Signature;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>A download that failed or was refused, with the sentence the admin sees.</summary>
internal sealed class UpdateRefusedException : Exception
{
    public UpdateRefusedException()
    {
    }

    public UpdateRefusedException(string message)
        : base(message)
    {
    }

    public UpdateRefusedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// The verified download. Nothing of the zip is requested before its .b3 and .minisig are fetched and the
/// signed statement holds for this version, file name and hash; afterwards the zip's BLAKE3 hash and file
/// signature are checked. A file that fails any check is deleted.
/// </summary>
internal sealed partial class UpdateDownload
{
    private const int SmallFile = 1024;
    private const long MaxZip = 200L * 1024 * 1024;
    private readonly UpdateHttp _http;
    private readonly IReadOnlyList<PublicKey> _keys;

    public UpdateDownload(UpdateHttp http, IReadOnlyList<PublicKey> keys)
    {
        _http = http;
        _keys = keys;
    }

    /// <summary>Downloads offer's zip to path, checked; throws UpdateRefusedException with the reason.</summary>
    public async Task RunAsync(UpdateStatus offer, string path, CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(offer);
        var asset = offer.Asset ?? throw new ArgumentException("not an offer", nameof(offer));
        var (key, signature, hash) = await ProofAsync(offer, asset, cancel).ConfigureAwait(false);
        FileDigests digests;
        try
        {
            digests = await FetchAsync(asset, path, cancel).ConfigureAwait(false);
        }
        catch (UpdateNetworkException error)
        {
            File.Delete(path);
            throw CouldNot(offer, error.Message);
        }
        catch (OperationCanceledException)
        {
            File.Delete(path);
            throw;
        }

        if (!string.Equals(digests.Blake3Hex, hash, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(path);
            throw new UpdateRefusedException($"The download of {ReleaseInfo.DisplayName} {offer.Version} didn't match its checksum, so it wasn't installed.");
        }

        try
        {
            Minisign.AcceptFile(signature, key, digests.Blake2b.Span);
        }
        catch (SignatureException)
        {
            File.Delete(path);
            throw NotSigned(offer);
        }
    }

    private async Task<(PublicKey Key, MinisignSignature Signature, string Hash)> ProofAsync(UpdateStatus offer, UpdateAsset asset, CancellationToken cancel)
    {
        string b3, text;
        try
        {
            b3 = await _http.TextAsync(asset.ChecksumUrl, SmallFile, "text/plain", TimeSpan.FromSeconds(30), cancel).ConfigureAwait(false);
            text = await _http.TextAsync(asset.SignatureUrl, SmallFile, "text/plain", TimeSpan.FromSeconds(30), cancel).ConfigureAwait(false);
        }
        catch (UpdateNetworkException error)
        {
            throw CouldNot(offer, error.Message);
        }

        var match = HashPattern().Match(b3);
        if (!match.Success)
        {
            throw CouldNot(offer, "its checksum file isn't readable");
        }

        var hash = match.Value.ToLowerInvariant();
        try
        {
            var signature = Minisign.Parse(text);
            var key = Minisign.AcceptStatement(signature, _keys, Minisign.Statement(offer.Version!, asset.Name, hash));
            return (key, signature, hash);
        }
        catch (SignatureException)
        {
            throw NotSigned(offer);
        }
    }

    private async Task<FileDigests> FetchAsync(UpdateAsset asset, string path, CancellationToken cancel)
    {
        var hashes = new Hashes();
        await using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        await _http.CopyAsync(
            asset.Url,
            MaxZip,
            "application/octet-stream",
            file,
            TimeSpan.FromMinutes(30),
            TimeSpan.FromSeconds(60),
            chunk => hashes.Add(chunk.Span),
            cancel).ConfigureAwait(false);
        await file.FlushAsync(cancel).ConfigureAwait(false);
        return hashes.Finish();
    }

    private static UpdateRefusedException NotSigned(UpdateStatus offer) =>
        new($"The download of {ReleaseInfo.DisplayName} {offer.Version} isn't signed with the {ReleaseInfo.DisplayName}'s release key, so it wasn't installed.");

    private static UpdateRefusedException CouldNot(UpdateStatus offer, string reason) =>
        new($"{ReleaseInfo.DisplayName} {offer.Version} couldn't be downloaded: {reason}. Try again, or download it from {offer.Page}");

    [GeneratedRegex("^[0-9A-Fa-f]{64}")]
    private static partial Regex HashPattern();
}
