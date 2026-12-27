#:include Models/*.cs

using NetworkManagement.Models;

// ========================================
// NETWORK MANAGEMENT SYSTEM
// ========================================

Console.WriteLine("========== NETWORK ANALYTICS v2 ==========\n");

// 1. Create Packets

var packets = new List<NetworkPacket>
{
    new TcpPacket("192.168.1.10", 120, 50000, 443, "SYN"),
    new UdpPacket("192.168.1.15", 12, 53000, 53),
    new TcpPacket("192.168.1.20", 250, 50001, 80, "ACK"),
    new UdpPacket("192.168.1.30", 80, 53001, 443),
    new TcpPacket("192.168.1.10", 300, 50002, 443, "PSH"),
    new TcpPacket("192.168.1.20", 170, 50003, 443, "ACK"),
    new IcmpPacket("192.168.1.40", 20, "Echo Request", 0),
    new UdpPacket("192.168.1.15", 45, 53002, 53),
    new TcpPacket("192.168.1.30", 210, 50004, 80, "ACK"),
    new UdpPacket("192.168.1.10", 90, 53003, 53)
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

// 5. Packet Details (Polymorphism)
Console.WriteLine("\n========== PACKET DETAILS ==========");

foreach (var packet in packets)
{
    Console.WriteLine(packet.GetPacketInfo());
}


// 6. High Traffic Detection
Console.WriteLine("\n========== HIGH TRAFFIC ==========");

var highTraffic = packets
    .Where(p => p.SizeKB > 200)
    .OrderByDescending(p => p.SizeKB);

foreach (var packet in highTraffic)
{
    Console.WriteLine(
        $"{packet.Protocol} | {packet.SourceIP} | {packet.SizeKB} KB"
    );
}