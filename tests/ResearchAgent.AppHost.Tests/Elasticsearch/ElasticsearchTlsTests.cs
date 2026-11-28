using System.Net;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using ResearchAgent.AppHost.Elasticsearch;

namespace ResearchAgent.AppHost.Tests.Elasticsearch;

/// <summary>
/// The local authority and server certificate for Elasticsearch, and the health check that trusts only that
/// authority, against a real HTTPS server on loopback standing in for Elasticsearch.
/// </summary>
public sealed class ElasticsearchTlsTests : IDisposable
{
    private static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;
    private readonly string _root = Directory.CreateTempSubdirectory("ra-es-certs-").FullName;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void The_server_certificate_chains_to_the_local_authority_and_names_every_host()
    {
        var certificates = ElasticsearchCertificates.EnsureCreated(Path.Combine(_root, "a"), _now);

        using var server = X509Certificate2.CreateFromPemFile(
            Path.Combine(certificates.Directory, ElasticsearchCertificates.CertificateFile),
            Path.Combine(certificates.Directory, ElasticsearchCertificates.KeyFile));
        using var authority = certificates.LoadAuthority();
        Assert.True(ElasticsearchCertificates.IsSignedBy(server, authority));
        Assert.All(ElasticsearchCertificates.DnsNames, name => Assert.True(server.MatchesHostname(name), name));
        Assert.True(server.HasPrivateKey);
    }

    [Fact]
    public void Certificates_are_kept_between_runs_and_renewed_before_they_expire()
    {
        var directory = Path.Combine(_root, "b");
        ElasticsearchCertificates.EnsureCreated(directory, _now);
        var first = File.ReadAllText(Path.Combine(directory, ElasticsearchCertificates.CaFile));

        ElasticsearchCertificates.EnsureCreated(directory, _now.AddDays(1));
        Assert.Equal(first, File.ReadAllText(Path.Combine(directory, ElasticsearchCertificates.CaFile)));

        ElasticsearchCertificates.EnsureCreated(directory, _now.AddDays(720));
        Assert.NotEqual(first, File.ReadAllText(Path.Combine(directory, ElasticsearchCertificates.CaFile)));
    }

    [Fact]
    public async Task The_health_check_passes_over_https_with_the_local_authority_and_the_password()
    {
        var certificates = ElasticsearchCertificates.EnsureCreated(Path.Combine(_root, "c"), _now);
        await using var server = await StartFakeElasticsearchAsync(certificates, password: "secret");

        var healthy = await CheckAsync(server, "secret", certificates);
        var wrongPassword = await CheckAsync(server, "nope", certificates);

        Assert.Equal(HealthStatus.Healthy, healthy.Status);
        Assert.Equal(HealthStatus.Unhealthy, wrongPassword.Status);
    }

    [Fact]
    public async Task The_health_check_refuses_a_server_signed_by_another_authority()
    {
        var served = ElasticsearchCertificates.EnsureCreated(Path.Combine(_root, "d"), _now);
        var trusted = ElasticsearchCertificates.EnsureCreated(Path.Combine(_root, "e"), _now);
        await using var server = await StartFakeElasticsearchAsync(served, password: "secret");

        var result = await CheckAsync(server, "secret", trusted);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    private static Task<HealthCheckResult> CheckAsync(WebApplication server, string password, ElasticsearchCertificates trusted) =>
        new ElasticsearchTlsHealthCheck(() => server.Urls.First().Replace("127.0.0.1", "localhost", StringComparison.Ordinal),
                _ => ValueTask.FromResult<string?>(password), trusted)
            .CheckHealthAsync(new HealthCheckContext(), Ct);

    private static async Task<WebApplication> StartFakeElasticsearchAsync(ElasticsearchCertificates certificates, string password)
    {
        var certificate = X509Certificate2.CreateFromPemFile(
            Path.Combine(certificates.Directory, ElasticsearchCertificates.CertificateFile),
            Path.Combine(certificates.Directory, ElasticsearchCertificates.KeyFile));
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.ConfigureKestrel(k => k.Listen(IPAddress.Loopback, 0, o => o.UseHttps(certificate)));
        var app = builder.Build();
        var expected = "Basic " + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("elastic:" + password));
        app.MapGet("/_cluster/health", (HttpRequest request) =>
            request.Headers.Authorization == expected ? Results.Ok(new { status = "green" }) : Results.Unauthorized());
        await app.StartAsync(Ct);
        return app;
    }
}
