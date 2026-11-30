/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:22.242969
+ Revised: 	2026/11/30 22:11:22.242969
*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>What a check found.</summary>
internal enum UpdateKind
{
    /// <summary>Nothing newer.</summary>
    UpToDate,

    /// <summary>A newer, complete, signed release.</summary>
    Available,

    /// <summary>Newer, but its zip, .b3 or .minisig is missing.</summary>
    NoBuild,

    /// <summary>Newer, but the admin skipped it (or a newer one).</summary>
    Skipped,

    /// <summary>Every source failed.</summary>
    Failed,
}

/// <summary>A release file and its proof files.</summary>
internal sealed record UpdateAsset(string Name, Uri Url, Uri ChecksumUrl, Uri SignatureUrl);

/// <summary>The result of a check.</summary>
internal sealed record UpdateStatus(UpdateKind Kind, string? Version = null, UpdateAsset? Asset = null, Uri? Page = null, IReadOnlyList<string>? Reasons = null);

/// <summary>One forge's latest release.</summary>
internal sealed record ForgeRelease(SemVersion Version, Uri Page, IReadOnlyDictionary<string, Uri> Files);

/// <summary>A place releases are published.</summary>
internal interface IReleaseSource
{
    /// <summary>Gets the source's name for messages.</summary>
    string Name { get; }

    /// <summary>The latest release, or an exception with a plain reason.</summary>
    Task<ForgeRelease> LatestAsync(CancellationToken cancel);
}

/// <summary>GitHub and GitLab's "latest release" answers.</summary>
internal sealed class ForgeSource : IReleaseSource
{
    private const int MaxAnswer = 1024 * 1024;
    private readonly UpdateHttp _http;
    private readonly Uri _url;
    private readonly Func<JsonElement, (string Tag, string Page, IEnumerable<(string Name, string Url)> Files)> _parse;

    private ForgeSource(string name, UpdateHttp http, Uri url, Func<JsonElement, (string, string, IEnumerable<(string, string)>)> parse)
    {
        Name = name;
        _http = http;
        _url = url;
        _parse = parse;
    }

    public string Name { get; }

    /// <summary>Both forges, GitHub first.</summary>
    public static IReadOnlyList<IReleaseSource> Both(UpdateHttp http) =>
    [
        new ForgeSource("GitHub", http, new Uri($"https://api.github.com/repos/{ReleaseInfo.Repository}/releases/latest"), Github),
        new ForgeSource("GitLab", http, new Uri($"https://gitlab.com/api/v4/projects/{Uri.EscapeDataString(ReleaseInfo.Repository)}/releases/permalink/latest"), Gitlab),
    ];

    public async Task<ForgeRelease> LatestAsync(CancellationToken cancel)
    {
        var text = await _http.TextAsync(_url, MaxAnswer, "application/json", TimeSpan.FromSeconds(30), cancel).ConfigureAwait(false);
        return Read(text, _parse);
    }

    /// <summary>Reads one answer with a forge's parser; a missing field is named.</summary>
    internal static ForgeRelease Read(string text, Func<JsonElement, (string Tag, string Page, IEnumerable<(string Name, string Url)> Files)> parse)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(text);
        }
        catch (JsonException)
        {
            throw new UpdateNetworkException("the answer wasn't readable");
        }

        using (document)
        {
            var (tag, page, files) = parse(document.RootElement);
            var version = SemVersion.Parse(tag) ?? throw new UpdateNetworkException("the release tag isn't a version");
            var map = new Dictionary<string, Uri>(StringComparer.Ordinal);
            foreach (var (name, url) in files)
            {
                map[name] = new Uri(url);
            }

            return new ForgeRelease(version, new Uri(page), map);
        }
    }

    internal static (string, string, IEnumerable<(string, string)>) Github(JsonElement root) =>
        (Text(root, "tag_name"), Text(root, "html_url"),
            Field(root, "assets").EnumerateArray().Select(a => (Text(a, "name"), Text(a, "browser_download_url"))).ToList());

    internal static (string, string, IEnumerable<(string, string)>) Gitlab(JsonElement root) =>
        (Text(root, "tag_name"), Text(Field(root, "_links"), "self"),
            Field(Field(root, "assets"), "links").EnumerateArray()
                .Select(l => (Text(l, "name"), l.TryGetProperty("direct_asset_url", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString()! : Text(l, "url")))
                .ToList());

    private static JsonElement Field(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value
            : throw new UpdateNetworkException($"the answer has no {name}");

    private static string Text(JsonElement element, string name) =>
        Field(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString()! : throw new UpdateNetworkException($"the answer has no {name}");
}

/// <summary>Asks every source at once and decides what to offer.</summary>
internal static class UpdateCheck
{
    public static async Task<UpdateStatus> RunAsync(IReadOnlyList<IReleaseSource> sources, SemVersion current, string? skipped, CancellationToken cancel)
    {
        var answers = await Task.WhenAll(sources.Select(source => Ask(source, cancel))).ConfigureAwait(false);
        ForgeRelease? best = null;
        foreach (var (release, _) in answers)
        {
            if (release is not null && (best is null || release.Version.CompareTo(best.Version) > 0))
            {
                best = release;
            }
        }

        if (best is null)
        {
            return new UpdateStatus(UpdateKind.Failed, Reasons: answers.Select(a => a.Reason!).ToList());
        }

        return Decide(best, current, SemVersion.Parse(skipped));
    }

    private static UpdateStatus Decide(ForgeRelease best, SemVersion current, SemVersion? skipped)
    {
        if (best.Version.CompareTo(current) <= 0 || (best.Version.IsPreRelease && !current.IsPreRelease))
        {
            return new UpdateStatus(UpdateKind.UpToDate);
        }

        var version = best.Version.Text;
        if (skipped is not null && skipped.CompareTo(best.Version) >= 0)
        {
            return new UpdateStatus(UpdateKind.Skipped, version);
        }

        var name = $"{ReleaseInfo.App}-{version}.zip";
        if (!best.Files.TryGetValue(name, out var zip)
            || !best.Files.TryGetValue(ReleaseInfo.ChecksumName(name), out var checksum)
            || !best.Files.TryGetValue(ReleaseInfo.SignatureName(name), out var signature))
        {
            return new UpdateStatus(UpdateKind.NoBuild, version);
        }

        return new UpdateStatus(UpdateKind.Available, version, new UpdateAsset(name, zip, checksum, signature), best.Page);
    }

    private static async Task<(ForgeRelease? Release, string? Reason)> Ask(IReleaseSource source, CancellationToken cancel)
    {
        try
        {
            return (await source.LatestAsync(cancel).ConfigureAwait(false), null);
        }
        catch (UpdateNetworkException error)
        {
            return (null, $"{source.Name}: {error.Message}");
        }
        catch (UriFormatException)
        {
            return (null, $"{source.Name}: the answer has an unreadable address");
        }
        catch (InvalidOperationException)
        {
            return (null, $"{source.Name}: the answer wasn't readable");
        }
    }
}
