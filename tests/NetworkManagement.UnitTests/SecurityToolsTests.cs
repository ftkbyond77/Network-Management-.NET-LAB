using System.Net;
using System.Net.Sockets;
using System.Text;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Application.Users;
using NetworkManagement.Domain.Enums;
using NetworkManagement.Infrastructure.NetworkCollectors.Processes;
using NetworkManagement.Infrastructure.SecurityTesting;

namespace NetworkManagement.UnitTests;

public class SecurityToolsTests
{
    [Theory]
    [InlineData("8.8.8.8", TargetScope.Public)]
    [InlineData("2606:4700:4700::1111", TargetScope.Public)]
    [InlineData("192.168.1.1", TargetScope.Private)]
    [InlineData("::ffff:10.0.0.1", TargetScope.Private)]
    [InlineData("fd00::1", TargetScope.Private)]
    [InlineData("127.0.0.1", null)]
    [InlineData("::1", null)]
    [InlineData("::ffff:127.0.0.1", null)]
    [InlineData("0.0.0.0", null)]
    [InlineData("169.254.169.254", null)]
    [InlineData("fe80::1", null)]
    [InlineData("224.0.0.1", null)]
    [InlineData("64:ff9b::7f00:1", null)]
    [InlineData("2002:7f00:1::", null)]
    public void Addresses_are_public_private_or_forbidden(string address, TargetScope? expected) =>
        AddressPolicy.Classify(IPAddress.Parse(address), new SecurityTestingOptions()).Should().Be(expected);

    [Theory]
    [InlineData("https://example.com/a", true)]
    [InlineData("https://EXAMPLE.com:8443/", true)]
    [InlineData("https://example.com.evil.test/", false)]
    [InlineData("https://example.com@evil.test/", false)]
    [InlineData("ftp://example.com/", false)]
    [InlineData("/relative", false)]
    public void A_web_address_must_be_on_the_host(string url, bool expected) =>
        TestTarget.IsOnHost(url, "example.com").Should().Be(expected);

    [Fact]
    public void A_proof_of_ownership_ends_after_some_time()
    {
        var target = new KnownTarget(new TestTarget(), 1, TargetScope.Public, DateTime.UtcNow.AddDays(-1), "");
        target.IsVerified.Should().BeTrue();
        (target with { VerifiedUtc = DateTime.UtcNow.AddDays(-91) }).IsVerified.Should().BeFalse();
        (target with { VerifiedUtc = null }).IsVerified.Should().BeFalse();
    }

    // Test values from RFC 6238, appendix B, shortened to six digits.
    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(2000000000, "279037")]
    public void Codes_follow_the_standard(long seconds, string expected) =>
        OneTimePassword.GetCode(Encoding.ASCII.GetBytes("12345678901234567890"), seconds / 30).Should().Be(expected);

    [Fact]
    public void A_code_works_once_and_only_near_its_time()
    {
        var secret = OneTimePassword.CreateSecret();
        var now = DateTime.UtcNow;
        var step = OneTimePassword.GetStep(now);
        var code = OneTimePassword.GetCode(secret, step);

        OneTimePassword.Verify(secret, code, now, 0).Should().Be(step);
        OneTimePassword.Verify(secret, code, now, step).Should().BeNull("it was used already");
        OneTimePassword.Verify(secret, code, now.AddMinutes(5), 0).Should().BeNull();
        OneTimePassword.Verify(secret, "", now, 0).Should().BeNull();
    }

    [Fact]
    public void Secrets_are_written_for_authenticator_apps() =>
        OneTimePassword.ToBase32(Encoding.ASCII.GetBytes("foobar")).Should().Be("MZXW6YTBOI");

    [Fact]
    public void Windows_tells_which_program_uses_a_port()
    {
        if (!OperatingSystem.IsWindows()) return;

        using var tcp = new TcpListener(IPAddress.Loopback, 0);
        tcp.Start();
        using var udp = new UdpClient(0, AddressFamily.InterNetworkV6);
        var lookup = new WindowsProcessLookup();
        lookup.Refresh();

        var me = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
        lookup.Find(TransportProtocol.Tcp, ((IPEndPoint)tcp.LocalEndpoint).Port).Should().Be(me);
        lookup.Find(TransportProtocol.Udp, ((IPEndPoint)udp.Client.LocalEndPoint!).Port).Should().Be(me);
    }
}
