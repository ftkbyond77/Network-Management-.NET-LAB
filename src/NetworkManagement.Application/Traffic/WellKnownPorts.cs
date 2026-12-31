namespace NetworkManagement.Application.Traffic;

/// <summary>A port number suggests a service but does not prove it.</summary>
public static class WellKnownPorts
{
    private static readonly Dictionary<int, string> Names = new()
    {
        [20] = "FTP data",
        [21] = "FTP",
        [22] = "SSH",
        [23] = "Telnet",
        [25] = "SMTP",
        [53] = "DNS",
        [67] = "DHCP",
        [68] = "DHCP",
        [80] = "HTTP",
        [110] = "POP3",
        [123] = "NTP",
        [137] = "NetBIOS",
        [138] = "NetBIOS",
        [139] = "NetBIOS",
        [143] = "IMAP",
        [161] = "SNMP",
        [389] = "LDAP",
        [443] = "HTTPS",
        [445] = "SMB",
        [465] = "SMTPS",
        [587] = "SMTP",
        [853] = "DNS over TLS",
        [993] = "IMAPS",
        [995] = "POP3S",
        [1433] = "SQL Server",
        [1900] = "SSDP",
        [3306] = "MySQL",
        [3389] = "Remote Desktop",
        [5353] = "mDNS",
        [5355] = "LLMNR",
        [5432] = "PostgreSQL",
        [6379] = "Redis",
        [8080] = "HTTP"
    };

    public static string? Find(int port) => Names.GetValueOrDefault(port);
}
