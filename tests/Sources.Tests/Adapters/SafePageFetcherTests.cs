using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Sources.Adapters;
using Sources.Application.Common;

namespace Sources.Tests.Adapters;

/// <summary>Runs against a real loopback server. Production refuses loopback; these tests allow it explicitly.</summary>
public sealed class SafePageFetcherTests : IAsyncLifetime
{
    private WebApplication? _server;
    private Uri _base = null!;

    public async ValueTask InitializeAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        _server = builder.Build();
        _server.MapGet("/page", () => Results.Content("<html><body><p>Hello from the test page.</p></body></html>", "text/html"));
        _server.MapGet("/redirect", () => Results.Redirect("/page"));
        _server.MapGet("/to-metadata", () => Results.Redirect("http://169.254.169.254/latest/meta-data"));
        _server.MapGet("/loop", () => Results.Redirect("/loop"));
        _server.MapGet("/big", () => Results.Content(new string('a', 200_000), "text/plain"));
        _server.MapGet("/pdf", () => Results.Bytes([1, 2, 3], "application/pdf"));
        _server.MapGet("/missing", () => Results.NotFound());
        await _server.StartAsync();
        _base = new Uri(_server.Urls.First());
    }

    public async ValueTask DisposeAsync()
    {
        if (_server is not null)
        {
            await _server.DisposeAsync();
        }
    }

    private static SafePageFetcher LoopbackAllowed(FetchOptions? options = null) =>
        new(options ?? new FetchOptions(), ip => IPAddress.IsLoopback(ip) || Sources.Application.CaptureSnapshot.AddressPolicy.IsPublic(ip),
            (host, ct) => Dns.GetHostAddressesAsync(host, ct));

    [Fact]
    public async Task Production_rules_refuse_loopback()
    {
        using var fetcher = new SafePageFetcher(new FetchOptions());
        var result = await fetcher.FetchAsync(new Uri(_base, "/page"), TestContext.Current.CancellationToken);
        Assert.Equal(SourcesErrors.BlockedAddress, result.Error);
    }

    [Fact]
    public async Task Fetches_a_page_and_follows_redirects()
    {
        using var fetcher = LoopbackAllowed();
        var result = await fetcher.FetchAsync(new Uri(_base, "/redirect"), TestContext.Current.CancellationToken);
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Message : null);
        Assert.Equal("/page", result.Value.FinalUrl.AbsolutePath);
        Assert.Equal("text/html", result.Value.ContentType);
    }

    [Fact]
    public async Task A_redirect_to_a_private_address_is_refused()
    {
        using var fetcher = LoopbackAllowed();
        var result = await fetcher.FetchAsync(new Uri(_base, "/to-metadata"), TestContext.Current.CancellationToken);
        Assert.Equal(SourcesErrors.BlockedAddress, result.Error);
    }

    [Fact]
    public async Task Redirect_loops_stop_at_the_limit()
    {
        using var fetcher = LoopbackAllowed(new FetchOptions { MaxRedirects = 3 });
        var result = await fetcher.FetchAsync(new Uri(_base, "/loop"), TestContext.Current.CancellationToken);
        Assert.Equal(SourcesErrors.TooManyRedirects, result.Error);
    }

    [Fact]
    public async Task Size_and_type_limits_apply()
    {
        using var fetcher = LoopbackAllowed(new FetchOptions { MaxBytes = 100_000 });
        Assert.Equal(SourcesErrors.TooLarge, (await fetcher.FetchAsync(new Uri(_base, "/big"), TestContext.Current.CancellationToken)).Error);
        Assert.Equal(SourcesErrors.UnsupportedContent.Code, (await fetcher.FetchAsync(new Uri(_base, "/pdf"), TestContext.Current.CancellationToken)).Error.Code);
        Assert.Equal(SourcesErrors.FetchFailed.Code, (await fetcher.FetchAsync(new Uri(_base, "/missing"), TestContext.Current.CancellationToken)).Error.Code);
    }
}
