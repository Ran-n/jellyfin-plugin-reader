/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:28.879110
+ Revised: 	2026/11/30 22:11:28.879110
*/

using System;
using System.Linq;
using System.Text;
using Jellyfin.Plugin.Reader.Update.Signature;
using NSec.Cryptography;
using Xunit;
using NSecKey = NSec.Cryptography.PublicKey;
using PublicKey = Jellyfin.Plugin.Reader.Update.Signature.PublicKey;

namespace Jellyfin.Plugin.Reader.Tests;

/// <summary>The minisign format: accepted only for its own statement, key and bytes; malformed text named.</summary>
public class MinisignTests
{
    private const string Name = "jellyfin-plugin-reader-0.2.0.zip";
    private static readonly byte[] _data = Encoding.ASCII.GetBytes("PK a plugin zip");
    private readonly SecretKey _key = SecretKey.Generate();

    private static string Statement(string version = "0.2.0", string name = Name, byte[]? data = null) =>
        Minisign.Statement(version, name, Hashes.Of(data ?? _data).Blake3Hex);

    private string Signed() => Minisign.Sign(_key, Hashes.Of(_data).Blake2b.Span, Statement());

    [Fact]
    public void AGenuineSignatureIsAccepted()
    {
        var signature = Minisign.Parse(Signed());
        var signer = Minisign.AcceptStatement(signature, [_key.Public], Statement());
        Minisign.AcceptFile(signature, signer, Hashes.Of(_data).Blake2b.Span);
        Assert.Equal(_key.Public, signer);
    }

    [Fact]
    public void EitherTrustedKeyIsEnough() =>
        Assert.Equal(_key.Public, Minisign.AcceptStatement(Minisign.Parse(Signed()), [SecretKey.Generate().Public, _key.Public], Statement()));

    [Fact]
    public void AStrangersKeyIsRefused()
    {
        var error = Assert.Throws<SignatureException>(() => Minisign.AcceptStatement(Minisign.Parse(Signed()), [SecretKey.Generate().Public], Statement()));
        Assert.Equal(SignatureProblem.NotSigned, error.Problem);
    }

    [Theory]
    [InlineData("0.1.0", Name, false)]
    [InlineData("0.2.0", "jellyfin-plugin-reader-0.2.0-other.zip", false)]
    [InlineData("0.2.0", Name, true)]
    public void AnotherStatementIsRefused(string version, string name, bool otherBytes)
    {
        var expected = Statement(version, name, otherBytes ? Encoding.ASCII.GetBytes("other") : null);
        var error = Assert.Throws<SignatureException>(() => Minisign.AcceptStatement(Minisign.Parse(Signed()), [_key.Public], expected));
        Assert.Equal(SignatureProblem.WrongStatement, error.Problem);
    }

    [Fact]
    public void OtherBytesFailTheFileSignature()
    {
        var signature = Minisign.Parse(Signed());
        var error = Assert.Throws<SignatureException>(() => Minisign.AcceptFile(signature, _key.Public, Hashes.Of(Encoding.ASCII.GetBytes("tampered")).Blake2b.Span));
        Assert.Equal(SignatureProblem.NotForThisFile, error.Problem);
    }

    [Fact]
    public void TheUntrustedCommentAndCrlfChangeNothing()
    {
        var text = Signed().Replace("signature from jellyfin-plugin-reader-sign", "anything", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal);
        Assert.Equal(_key.Public, Minisign.AcceptStatement(Minisign.Parse(text), [_key.Public], Statement()));
    }

    [Fact]
    public void AChangedKeyIdIsRefused()
    {
        var lines = Signed().Split('\n');
        var raw = Convert.FromBase64String(lines[1]);
        raw[2] ^= 1;
        lines[1] = Convert.ToBase64String(raw);
        Assert.Throws<SignatureException>(() => Minisign.AcceptStatement(Minisign.Parse(string.Join('\n', lines)), [_key.Public], Statement()));
    }

    [Fact]
    public void AForgedCommentIsRefused()
    {
        var forged = Signed().Replace("version:0.2.0", "version:9.9.9", StringComparison.Ordinal);
        Assert.Throws<SignatureException>(() => Minisign.AcceptStatement(Minisign.Parse(forged), [_key.Public], Statement("9.9.9")));
    }

    [Theory]
    [InlineData("", "untrusted comment")]
    [InlineData("untrusted comment: x", "signature line is missing")]
    [InlineData("untrusted comment: x\nnot base64!\ntrusted comment: t\nAAAA", "isn't base64")]
    [InlineData("untrusted comment: x\nRWQAAAA=\ntrusted comment: t\nAAAA", "legacy mode")]
    [InlineData("untrusted comment: x\nWFgAAAA=\ntrusted comment: t\nAAAA", "algorithm is unknown")]
    [InlineData("untrusted comment: x\nRURBQUFB\ntrusted comment: t\nAAAA", "wrong length")]
    public void MalformedSignaturesAreNamed(string text, string reason)
    {
        var error = Assert.Throws<SignatureException>(() => Minisign.Parse(text));
        Assert.Equal(SignatureProblem.Unreadable, error.Problem);
        Assert.Contains(reason, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void SigningRefusesAMultiLineComment() =>
        Assert.Throws<ArgumentException>(() => Minisign.Sign(_key, new byte[64], "two\nlines"));

    [Fact]
    public void KeysRoundTripInBothForms()
    {
        var key = _key.Public;
        Assert.Equal(key, PublicKey.FromHex(key.ToHex()));
        Assert.Equal(key, PublicKey.FromMinisign(key.ToMinisign()));
        Assert.StartsWith("RW", key.ToMinisign(), StringComparison.Ordinal);
        Assert.Equal(56, key.ToMinisign().Length);
        Assert.Equal(key.ToHex(), SecretKey.FromHex("  " + _key.ToHex() + "\r\n").Public.ToHex());
    }

    [Fact]
    public void AMinisignKeyWithAWrongIdIsRefused()
    {
        var raw = Convert.FromBase64String(_key.Public.ToMinisign());
        raw[3] ^= 1;
        Assert.Throws<SignatureException>(() => PublicKey.FromMinisign(Convert.ToBase64String(raw)));
    }

    [Fact]
    public void TheBuiltInKeysAreTwoDistinctKeys()
    {
        Assert.Equal(2, ReleaseKeys.BuiltIn.Count);
        Assert.NotEqual(ReleaseKeys.BuiltIn[0], ReleaseKeys.BuiltIn[1]);
    }

    /// <summary>What Sign writes holds under libsodium (NSec), the library minisign itself uses.</summary>
    [Fact]
    public void ContractWithLibsodium()
    {
        var lines = Signed().Split('\n');
        var first = Convert.FromBase64String(lines[1]);
        var global = Convert.FromBase64String(lines[3]);
        var comment = lines[2]["trusted comment: ".Length..];
        var key = NSecKey.Import(SignatureAlgorithm.Ed25519, Convert.FromHexString(_key.Public.ToHex()), KeyBlobFormat.RawPublicKey);
        var blake2b = HashAlgorithm.Blake2b_512.Hash(_data);
        Assert.Equal("ED", Encoding.ASCII.GetString(first, 0, 2));
        Assert.True(SignatureAlgorithm.Ed25519.Verify(key, blake2b, first.AsSpan(10)));
        Assert.True(SignatureAlgorithm.Ed25519.Verify(key, [.. first.AsSpan(10), .. Encoding.UTF8.GetBytes(comment)], global));
        Assert.True(Hashes.Of(_data).Blake2b.Span.SequenceEqual(blake2b));
    }
}
