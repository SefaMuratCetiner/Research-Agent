using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace ResearchAgent.AppHost.Elasticsearch;

/// <summary>
/// A local certificate authority and a server certificate for Elasticsearch, created on the first run and kept in a
/// folder next to the AppHost (ignored by git). Elasticsearch serves HTTPS with the server certificate; the collector
/// and the AppHost health check trust only this authority. The authority's private key is never written, so nothing
/// else can be signed with it; delete the folder to start over.
/// </summary>
public sealed class ElasticsearchCertificates
{
    public const string CaFile = "ca.crt";
    public const string CertificateFile = "elasticsearch.crt";
    public const string KeyFile = "elasticsearch.key";

    /// <summary>Names the collector and the host use to reach Elasticsearch.</summary>
    public static readonly string[] DnsNames = ["elasticsearch", "localhost", "host.docker.internal"];

    private static readonly TimeSpan _lifetime = TimeSpan.FromDays(730);
    private static readonly TimeSpan _renewBefore = TimeSpan.FromDays(30);

    private ElasticsearchCertificates(string directory) => Directory = directory;

    public string Directory { get; }

    public string CaPath => Path.Combine(Directory, CaFile);

    /// <summary>Returns the certificates in <paramref name="directory"/>, creating them when missing or close to expiry.</summary>
    public static ElasticsearchCertificates EnsureCreated(string directory, DateTimeOffset now)
    {
        var certificates = new ElasticsearchCertificates(directory);
        if (!certificates.AreUsable(now))
        {
            certificates.Create(now);
        }

        return certificates;
    }

    /// <summary>Loads the authority, for validating the server certificate.</summary>
    public X509Certificate2 LoadAuthority() => X509CertificateLoader.LoadCertificateFromFile(CaPath);

    private bool AreUsable(DateTimeOffset now)
    {
        var files = new[] { CaFile, CertificateFile, KeyFile }.Select(f => Path.Combine(Directory, f));
        if (!files.All(File.Exists))
        {
            return false;
        }

        try
        {
            using var server = X509Certificate2.CreateFromPemFile(Path.Combine(Directory, CertificateFile), Path.Combine(Directory, KeyFile));
            using var authority = LoadAuthority();
            return server.NotAfter.ToUniversalTime() > (now + _renewBefore).UtcDateTime
                && DnsNames.All(name => server.MatchesHostname(name))
                && IsSignedBy(server, authority);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private void Create(DateTimeOffset now)
    {
        System.IO.Directory.CreateDirectory(Directory);
        var notBefore = now.AddMinutes(-5);

        using var caKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var caRequest = new CertificateRequest("CN=ResearchAgent local Elasticsearch CA", caKey, HashAlgorithmName.SHA256);
        caRequest.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 0, true));
        caRequest.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        caRequest.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(caRequest.PublicKey, false));
        using var authority = caRequest.CreateSelfSigned(notBefore, now + _lifetime + TimeSpan.FromDays(1));

        using var serverKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=elasticsearch", serverKey, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        foreach (var name in DnsNames)
        {
            names.AddDnsName(name);
        }

        names.AddIpAddress(IPAddress.Loopback);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(authority, true, false));
        using var server = request.Create(authority, notBefore, now + _lifetime, RandomNumberGenerator.GetBytes(16));

        File.WriteAllText(Path.Combine(Directory, KeyFile), serverKey.ExportPkcs8PrivateKeyPem());
        File.WriteAllText(Path.Combine(Directory, CertificateFile), server.ExportCertificatePem());
        File.WriteAllText(CaPath, authority.ExportCertificatePem());
    }

    /// <summary>True when <paramref name="server"/> chains to <paramref name="authority"/> and to nothing else.</summary>
    public static bool IsSignedBy(X509Certificate2 server, X509Certificate2 authority)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy.TrustMode = X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(authority);
        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
        return chain.Build(server);
    }
}
