using System.Net;
using Sources.Application.CaptureSnapshot;

namespace Sources.Tests.Application.CaptureSnapshot;

public sealed class AddressPolicyTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.1.1")]
    [InlineData("169.254.169.254")]
    [InlineData("100.64.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("224.0.0.1")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("fd00::1")]
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("64:ff9b::a00:1")]
    public void Refuses_non_public_addresses(string address) => Assert.False(AddressPolicy.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("172.32.0.1")]
    [InlineData("2606:4700:4700::1111")]
    public void Allows_public_addresses(string address) => Assert.True(AddressPolicy.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("http://localhost/x")]
    [InlineData("http://api.localhost/x")]
    [InlineData("http://metadata.google.internal/")]
    [InlineData("http://user:pass@example.com/")]
    [InlineData("ftp://example.com/")]
    [InlineData("file:///etc/passwd")]
    [InlineData("http://[::1]/")]
    [InlineData("http://169.254.169.254/latest/meta-data")]
    public void Refuses_unsafe_urls(string url) => Assert.False(AddressPolicy.IsAllowedUri(new Uri(url)));

    [Fact]
    public void Allows_a_public_https_url() => Assert.True(AddressPolicy.IsAllowedUri(new Uri("https://learn.microsoft.com/dotnet")));
}
