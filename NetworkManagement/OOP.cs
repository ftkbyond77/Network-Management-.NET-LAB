#:include Models/NetworkPacket.cs

using NetworkManagement.Models;

Console.WriteLine("========== NETWORK ANALYTICS ==========\n");

// 1. Create Network Packets

var packets = new List<NetworkPacket>
{
    new NetworkPacket("192.168.1.10", "TCP", 443, 120),
    new NetworkPacket("192.168.1.15", "UDP", 53, 12),
    new NetworkPacket("192.168.1.20", "TCP", 80, 250),
    new NetworkPacket("192.168.1.30", "UDP", 443, 80),
    new NetworkPacket("192.168.1.10", "TCP", 443, 300),
    new NetworkPacket("192.168.1.20", "TCP", 443, 170),
    new NetworkPacket("192.168.1.40", "ICMP", 0, 20),
    new NetworkPacket("192.168.1.15", "UDP", 53, 45),
    new NetworkPacket("192.168.1.30", "TCP", 80, 210),
    new NetworkPacket("192.168.1.10", "UDP", 53, 90)
};

// 2. General Statistics

int totalPackets = packets.Count;

double totalTraffic = packets.Sum(p => p.SizeKB);

double averagePacket = packets.Average(p => p.SizeKB);

int uniqueIPs = packets
    .Select(p => p.SourceIP)
    .Distinct()
    .Count();

Console.WriteLine($"Total Packets   : {totalPackets}");
Console.WriteLine($"Unique IPs      : {uniqueIPs}");
Console.WriteLine($"Total Traffic   : {totalTraffic} KB");
Console.WriteLine($"Average Packet  : {averagePacket:F2} KB");

// 3. Protocol Analytics

Console.WriteLine("\n========== PROTOCOL ANALYTICS ==========");

var protocolStats = packets
    .GroupBy(p => p.Protocol)
    .Select(g => new
    {
        Protocol = g.Key,
        Count = g.Count(),
        TotalKB = g.Sum(p => p.SizeKB)
    })
    .OrderByDescending(x => x.Count);

foreach (var item in protocolStats)
{
    Console.WriteLine(
        $"{item.Protocol,-6}: {item.Count} Packets | {item.TotalKB} KB"
    );
}

// 4. IP Analytics

Console.WriteLine("\n========== IP ANALYTICS ==========");

var ipStats = packets
    .GroupBy(p => p.SourceIP)
    .Select(g => new
    {
        IP = g.Key,
        PacketCount = g.Count(),
        TotalKB = g.Sum(p => p.SizeKB)
    })
    .OrderByDescending(x => x.TotalKB);

foreach (var item in ipStats)
{
    Console.WriteLine(
        $"{item.IP,-16}: {item.TotalKB} KB ({item.PacketCount} Packets)"
    );
}

// 5. Top 3 Traffic Sources

Console.WriteLine("\n========== TOP 3 SOURCES ==========");

var topSources = ipStats.Take(3);

foreach (var item in topSources)
{
    Console.WriteLine($"{item.IP} - {item.TotalKB} KB");
}

// 6. High Traffic Detection

Console.WriteLine("\n========== HIGH TRAFFIC ==========");

var highTraffic = packets
    .Where(p => p.SizeKB > 200)
    .OrderByDescending(p => p.SizeKB);

foreach (var packet in highTraffic)
{
    Console.WriteLine(
        $"{packet.SourceIP} | {packet.Protocol} | {packet.SizeKB} KB"
    );
}



Console.WriteLine("============== Polymorphism ===============")
var packets = new List<NetworkPacket>
{
    new TcpPacket(
        "192.168.1.10", 120, 50000, 443, "SYN"
    ),
    new UdpPacket(
        "192.168.1.15", 12, 53000, 53
    ),
    new IcmpPacket(
        "192.168.1.40", 20, "Echo Request", 0
    )
};

