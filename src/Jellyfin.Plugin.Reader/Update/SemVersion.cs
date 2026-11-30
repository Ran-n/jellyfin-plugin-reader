/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:19.753198
+ Revised: 	2026/11/30 22:11:19.753198
*/

using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>A semantic version: major.minor.patch with an optional pre-release part.</summary>
internal sealed partial record SemVersion(int Major, int Minor, int Patch, string Pre) : IComparable<SemVersion>
{
    /// <summary>Gets the version as written, without a leading "v".</summary>
    public string Text => Pre.Length == 0 ? $"{Major}.{Minor}.{Patch}" : $"{Major}.{Minor}.{Patch}-{Pre}";

    /// <summary>Gets a value indicating whether this is a pre-release.</summary>
    public bool IsPreRelease => Pre.Length > 0;

    /// <summary>Reads "1.2.3", "v1.2.3", "1.2.3-rc.1" or "1.2.3+build"; null for anything else.</summary>
    /// <param name="text">The text.</param>
    /// <returns>The version or null.</returns>
    public static SemVersion? Parse(string? text)
    {
        if (text is null || text.Length > 64)
        {
            return null;
        }

        var match = Pattern().Match(text);
        if (!match.Success)
        {
            return null;
        }

        int Number(int group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
        return new SemVersion(Number(1), Number(2), Number(3), match.Groups[4].Value);
    }

    /// <summary>A version from .NET's four-part form (the fourth part is ignored).</summary>
    /// <param name="version">The version.</param>
    /// <returns>The semantic version.</returns>
    public static SemVersion From(Version version) => new(version.Major, version.Minor, Math.Max(0, version.Build), string.Empty);

    /// <inheritdoc />
    public int CompareTo(SemVersion? other)
    {
        if (other is null)
        {
            return 1;
        }

        var order = (Major, Minor, Patch).CompareTo((other.Major, other.Minor, other.Patch));
        return order != 0 ? Math.Sign(order) : ComparePre(Pre, other.Pre);
    }

    /// <inheritdoc />
    public override string ToString() => Text;

    // semver's pre-release order: no pre-release is newest; numeric parts compare as numbers and sort before text.
    private static int ComparePre(string a, string b)
    {
        if (a == b)
        {
            return 0;
        }

        if (a.Length == 0 || b.Length == 0)
        {
            return a.Length == 0 ? 1 : -1;
        }

        var left = a.Split('.');
        var right = b.Split('.');
        for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            if (i >= left.Length || i >= right.Length)
            {
                return i >= left.Length ? -1 : 1;
            }

            var order = ComparePart(left[i], right[i]);
            if (order != 0)
            {
                return order;
            }
        }

        return 0;
    }

    private static int ComparePart(string x, string y)
    {
        var xNumber = long.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out var nx);
        var yNumber = long.TryParse(y, NumberStyles.None, CultureInfo.InvariantCulture, out var ny);
        if (xNumber && yNumber)
        {
            return nx.CompareTo(ny);
        }

        if (xNumber != yNumber)
        {
            return xNumber ? -1 : 1;
        }

        return Math.Sign(string.CompareOrdinal(x, y));
    }

    [GeneratedRegex(@"^v?(\d{1,9})\.(\d{1,9})\.(\d{1,9})(?:-([0-9A-Za-z.-]+))?(?:\+[0-9A-Za-z.-]+)?$")]
    private static partial Regex Pattern();
}
