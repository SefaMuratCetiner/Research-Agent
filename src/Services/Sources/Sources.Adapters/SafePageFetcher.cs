using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using ResearchAgent.SharedKernel;
using Sources.Application;
using Sources.Application.Text;

namespace Sources.Adapters;

/// <summary>
/// Fetches public pages only. Every hop is checked against <see cref="AddressPolicy"/>: the URL, every address its
/// host resolves to, and (without a proxy) the exact address the socket connects to, which defeats DNS rebinding.
/// Redirects are followed by hand up to a limit; size and time are capped.
/// </summary>
public sealed class SafePageFetcher : IPageFetcher, IDisposable
{
    internal static readonly string[] SupportedTypes = ["text/html", "application/xhtml+xml", "text/plain"];

    private readonly HttpClient _http;
    private readonly FetchOptions _options;
    private readonly Func<IPAddress, bool> _isAllowed;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolve;

    public SafePageFetcher(FetchOptions options)
        : this(options, AddressPolicy.IsPublic, (host, ct) => Dns.GetHostAddressesAsync(host, ct))
    {
    }

    /// <summary>Tests swap the address rule to reach a loopback server; production always uses the public-only rule.</summary>
    internal SafePageFetcher(FetchOptions options, Func<IPAddress, bool> isAllowed, Func<string, CancellationToken, Task<IPAddress[]>> resolve)
    {
        _options = options;
        _isAllowed = isAllowed;
        _resolve = resolve;
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
            UseProxy = options.UseSystemProxy,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectTimeout = TimeSpan.FromSeconds(Math.Min(10, options.TimeoutSeconds)),
            MaxResponseHeadersLength = 64,
        };
        if (!options.UseSystemProxy)
        {
            handler.ConnectCallback = ConnectAsync;
        }

        _http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd(options.UserAgent);
        _http.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,text/plain;q=0.9,*/*;q=0.1");
    }

    public async Task<Result<FetchedPage>> FetchAsync(Uri url, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        try
        {
            return await FetchCoreAsync(url, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SourcesErrors.FetchTimeout;
        }
        catch (HttpRequestException ex) when (ex.InnerException is BlockedAddressException || ex is { InnerException.InnerException: BlockedAddressException })
        {
            return SourcesErrors.BlockedAddress;
        }
        catch (BlockedAddressException)
        {
            return SourcesErrors.BlockedAddress;
        }
        catch (HttpRequestException ex)
        {
            return SourcesErrors.FetchFailed.WithMessage(ex.Message);
        }
    }

    /// <summary>The same rules for robots.txt, which is fetched through the same guarded path.</summary>
    internal Task<Result<FetchedPage>> FetchAnyTextAsync(Uri url, CancellationToken cancellationToken) => FetchAsync(url, cancellationToken);

    private async Task<Result<FetchedPage>> FetchCoreAsync(Uri url, CancellationToken cancellationToken)
    {
        var current = url;
        for (var hop = 0; hop <= _options.MaxRedirects; hop++)
        {
            if (!AddressPolicy.IsAllowedScheme(current) || !string.IsNullOrEmpty(current.UserInfo))
            {
                return SourcesErrors.BlockedAddress;
            }

            await EnsureHostAllowedAsync(current.IdnHost, cancellationToken);

            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location)
            {
                current = location.IsAbsoluteUri ? location : new Uri(current, location);
                continue;
            }

            if (!response.IsSuccessStatusCode)
            {
                return SourcesErrors.FetchFailed.WithMessage($"The page answered {(int)response.StatusCode}.");
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant() ?? "text/html";
            if (!SupportedTypes.Contains(mediaType))
            {
                return SourcesErrors.UnsupportedContent.WithMessage($"Content type '{mediaType}' is not supported.");
            }

            if (response.Content.Headers.ContentLength > _options.MaxBytes)
            {
                return SourcesErrors.TooLarge;
            }

            var body = await ReadLimitedAsync(response.Content, cancellationToken);
            if (body is null)
            {
                return SourcesErrors.TooLarge;
            }

            return new FetchedPage(current, (int)response.StatusCode, mediaType, body, response.Content.Headers.ContentType?.CharSet);
        }

        return SourcesErrors.TooManyRedirects;
    }

    private async Task<byte[]?> ReadLimitedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > _options.MaxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }

    private async Task EnsureHostAllowedAsync(string host, CancellationToken cancellationToken)
    {
        var addresses = IPAddress.TryParse(host.Trim('[', ']'), out var literal) ? [literal] : await _resolve(host, cancellationToken);
        if (addresses.Length == 0 || !addresses.All(_isAllowed))
        {
            throw new BlockedAddressException();
        }
    }

    private async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = IPAddress.TryParse(host.Trim('[', ']'), out var literal) ? [literal] : await _resolve(host, cancellationToken);
        if (addresses.Length == 0 || !addresses.All(_isAllowed))
        {
            throw new BlockedAddressException();
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public void Dispose() => _http.Dispose();

    internal sealed class BlockedAddressException() : Exception("The address is not public.");
}
