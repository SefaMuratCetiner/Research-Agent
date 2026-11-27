using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace ResearchAgent.AppHost.Elasticsearch;

/// <summary>
/// Ready when Elasticsearch answers <c>/_cluster/health</c> over HTTPS with a certificate from the local authority.
/// The collector waits for it, so it never starts sending to a server it can't reach.
/// </summary>
public sealed class ElasticsearchTlsHealthCheck(Func<string> baseUrl, Func<CancellationToken, ValueTask<string?>> password,
    ElasticsearchCertificates certificates) : IHealthCheck
{
    public const string Name = "elasticsearch-tls";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        using var authority = certificates.LoadAuthority();
        using var handler = new SocketsHttpHandler
        {
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, certificate, _, errors) =>
                    certificate is not null
                    && (errors & ~SslPolicyErrors.RemoteCertificateChainErrors) == SslPolicyErrors.None
                    && IsSignedBy(certificate, authority),
            },
        };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(5) };
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(baseUrl()), "/_cluster/health"));
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes("elastic:" + await password(cancellationToken)));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        try
        {
            using var response = await client.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy($"Elasticsearch answered {(int)response.StatusCode}.");
        }
        catch (HttpRequestException e)
        {
            return HealthCheckResult.Unhealthy("Elasticsearch is not reachable over HTTPS.", e);
        }
    }

    private static bool IsSignedBy(X509Certificate certificate,
        X509Certificate2 authority)
    {
        using var server = X509CertificateLoader.LoadCertificate(certificate.GetRawCertData());
        return ElasticsearchCertificates.IsSignedBy(server, authority);
    }
}
