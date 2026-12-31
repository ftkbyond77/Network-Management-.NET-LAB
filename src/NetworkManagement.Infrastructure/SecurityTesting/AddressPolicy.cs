using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Infrastructure.SecurityTesting;

/// <summary>
/// Decides which addresses may be contacted. Without this, somebody could use
/// the server to reach things that only the server can see (SSRF).
/// </summary>
public static class AddressPolicy
{
    private static readonly IPNetwork[] PrivateNetworks = Parse(
        "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16", "100.64.0.0/10", "fc00::/7");

    // This computer, link-local (cloud metadata lives there), examples, multicast, tunnels to IPv4.
    private static readonly IPNetwork[] ForbiddenNetworks = Parse(
        "0.0.0.0/8", "127.0.0.0/8", "169.254.0.0/16", "192.0.0.0/24", "192.0.2.0/24", "198.18.0.0/15",
        "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/4", "240.0.0.0/4",
        "2001::/32", "2001:db8::/32", "2002::/16");

    private static readonly IPNetwork PublicIPv6 = IPNetwork.Parse("2000::/3");

    /// <returns>Null when the address must never be contacted.</returns>
    public static TargetScope? Classify(IPAddress address, SecurityTestingOptions options)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();

        if (IsInAllowedNetworks(address, options)) return TargetScope.Private;
        if (Contains(ForbiddenNetworks, address) || IsOwnContainerNetwork(address)) return null;
        if (Contains(PrivateNetworks, address)) return TargetScope.Private;

        return address.AddressFamily == AddressFamily.InterNetwork || PublicIPv6.Contains(address)
            ? TargetScope.Public
            : null;
    }

    /// <summary>All addresses of a name must fit: a mixed answer is suspicious.</summary>
    /// <exception cref="TestFailedException">An address does not fit.</exception>
    public static async Task<IPAddress> ResolveAsync(
        KnownTarget target, SecurityTestingOptions options, CancellationToken cancellationToken)
    {
        var host = target.Target.Host;
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        var fits = addresses.Length > 0 && addresses.All(a => target.Scope == TargetScope.BuiltIn
            ? IsInAllowedNetworks(a, options)
            : Classify(a, options) == target.Scope);

        if (!fits)
            throw new TestFailedException(
                $"Refused: {host} resolves to {string.Join(", ", addresses.Select(a => a.ToString()))}, outside the allowed networks.");

        return addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses[0];
    }

    private static bool IsInAllowedNetworks(IPAddress address, SecurityTestingOptions options) =>
        Contains(options.AllowedNetworks.Select(IPNetwork.Parse), address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);

    /// <summary>In Docker the database and other internal services are neighbours of this program.</summary>
    private static bool IsOwnContainerNetwork(IPAddress address) =>
        Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER") == "true"
        && NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(i => i.GetIPProperties().UnicastAddresses)
            .Where(own => own.Address.AddressFamily == address.AddressFamily)
            .Any(own => new IPNetwork(Mask(own.Address, own.PrefixLength), own.PrefixLength).Contains(address));

    private static IPAddress Mask(IPAddress address, int prefix)
    {
        var bytes = address.GetAddressBytes();
        for (var bit = prefix; bit < bytes.Length * 8; bit++)
            bytes[bit / 8] &= (byte)~(0x80 >> (bit % 8));
        return new IPAddress(bytes);
    }

    private static bool Contains(IEnumerable<IPNetwork> networks, IPAddress address) => networks.Any(n => n.Contains(address));

    private static IPNetwork[] Parse(params string[] networks) => networks.Select(n => IPNetwork.Parse(n)).ToArray();
}
