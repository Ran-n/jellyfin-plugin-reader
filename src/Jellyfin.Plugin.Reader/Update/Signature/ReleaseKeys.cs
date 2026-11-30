/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:21.683960
+ Revised: 	2026/11/30 22:11:21.683960
*/

using System.Collections.Generic;
using System.Linq;

namespace Jellyfin.Plugin.Reader.Update.Signature;

/// <summary>The release public keys built into the plugin: the signing key first, then the backup.</summary>
public static class ReleaseKeys
{
    private static readonly string[] _hex =
    [
        "04ec14c970db4e9c984e284852b7e9c862c2e39bf6aec240719b0516f6017568",
        "53416cdb1b13f6a0bad11fe63403ba6c057ae6ab6832e8085b5e60984d638214",
    ];

    /// <summary>Gets the keys, signing key first.</summary>
    public static IReadOnlyList<PublicKey> BuiltIn { get; } = _hex.Select(PublicKey.FromHex).ToArray();
}
