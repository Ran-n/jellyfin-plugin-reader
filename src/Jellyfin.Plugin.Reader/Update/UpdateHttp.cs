/*
+ Authors: 	Ran# <ran.hash@proton.me>
+ Created: 	2026/11/30 22:11:22.726316
+ Revised: 	2026/11/30 22:11:22.726316
*/

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;

namespace Jellyfin.Plugin.Reader.Update;

/// <summary>A network failure with a short reason that carries no URL or header.</summary>
internal sealed class UpdateNetworkException : Exception
{
    public UpdateNetworkException()
    {
    }

    public UpdateNetworkException(string message)
        : base(message)
    {
    }

    public UpdateNetworkException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// The updater's one HTTP client: HTTPS only (a redirect that leaves HTTPS is refused), answers capped in
/// size, a whole-request time limit and a limit on silence, and plain reasons.
/// </summary>
internal sealed class UpdateHttp
{
    private readonly HttpClient _client;

    public UpdateHttp(HttpClient client)
    {
        _client = client;
    }

    /// <summary>Fetches a small text answer.</summary>
    public async Task<string> TextAsync(Uri url, int maxBytes, string accept, TimeSpan total, CancellationToken cancel)
    {
        using var memory = new MemoryStream();
        await CopyAsync(url, maxBytes, accept, memory, total, TimeSpan.FromSeconds(10), null, cancel).ConfigureAwait(false);
        return System.Text.Encoding.UTF8.GetString(memory.GetBuffer(), 0, (int)memory.Length);
    }

    /// <summary>Streams an answer into target, at most maxBytes, calling chunk for each part.</summary>
    public async Task CopyAsync(
        Uri url,
        long maxBytes,
        string accept,
        Stream target,
        TimeSpan total,
        TimeSpan silence,
        Action<ReadOnlyMemory<byte>>? chunk,
        CancellationToken cancel)
    {
        ArgumentNullException.ThrowIfNull(url);
        ArgumentNullException.ThrowIfNull(target);
        Https(url);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(total);
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
            request.Headers.UserAgent.Add(new ProductInfoHeaderValue("jellyfin-plugin-reader", ReleaseInfo.Current.ToString(3)));
            using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            Https(response.RequestMessage?.RequestUri ?? url);
            if (response.StatusCode != HttpStatusCode.OK)
            {
                throw new UpdateNetworkException($"the server answered {(int)response.StatusCode}");
            }

            if (response.Content.Headers.ContentLength > maxBytes)
            {
                throw new UpdateNetworkException("the answer was too large");
            }

            using var body = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            await PumpAsync(body, target, maxBytes, silence, chunk, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
        {
            throw new UpdateNetworkException("the request timed out");
        }
        catch (HttpRequestException error)
        {
            throw new UpdateNetworkException(Reason(error), error);
        }
    }

    private static async Task PumpAsync(Stream body, Stream target, long maxBytes, TimeSpan silence, Action<ReadOnlyMemory<byte>>? chunk, CancellationToken cancel)
    {
        var buffer = new byte[64 * 1024];
        long received = 0;
        while (true)
        {
            using var quiet = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            quiet.CancelAfter(silence);
            var read = await body.ReadAsync(buffer, quiet.Token).ConfigureAwait(false);
            if (read == 0)
            {
                return;
            }

            received += read;
            if (received > maxBytes)
            {
                throw new UpdateNetworkException("the answer was too large");
            }

            chunk?.Invoke(buffer.AsMemory(0, read));
            await target.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
        }
    }

    private static void Https(Uri url)
    {
        if (url.Scheme != Uri.UriSchemeHttps)
        {
            throw new UpdateNetworkException("the server didn't use HTTPS");
        }
    }

    private static string Reason(HttpRequestException error) => error.InnerException switch
    {
        SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData } => "the server couldn't be found",
        AuthenticationException => "the secure connection failed",
        _ when error.HttpRequestError == HttpRequestError.NameResolutionError => "the server couldn't be found",
        _ when error.HttpRequestError == HttpRequestError.SecureConnectionError => "the secure connection failed",
        _ => "the connection failed",
    };
}
