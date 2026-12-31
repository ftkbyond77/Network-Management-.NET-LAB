using System.Net;
using System.Net.Sockets;

namespace NetworkManagement.Application.Validators;

public static class IpAddressText
{
    // IPAddress.TryParse also accepts shorthand such as "1" (0.0.0.1), which is
    // almost certainly a typing mistake, so IPv4 must be written in full.
    public static bool IsValid(string? text) =>
        IPAddress.TryParse(text, out var address)
        && (address.AddressFamily != AddressFamily.InterNetwork || address.ToString() == text);
}
