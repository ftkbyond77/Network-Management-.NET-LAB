using System.Linq;

// =======================================
// NETWORK MANAGEMENT SYSTEM
// TRAFFIC ANALYTICS ENGINE v1.0
// =======================================

Console.WriteLine("========== NETWORK ANALYTICS ==========\n");

// 1. Simulate Network Packets
var packets = new List<(
    string SourceIP,
    string Protocol,
    int DestinationPart,
    double SizeKB
)>
{
    ("192.168.1.10", "TCP", 443, 120),
    ("192.168.1.15", "UDP", 53, 12),
    ("192.168.1.20", "TCP", 80, 250),
    ("192.168.1.30", "UDP", 443, 80),
    ("192.168.1.10", "TCP", 443, 300),
    ("192.168.1.20", "TCP", 443, 170),
    ("192.168.1.40", "ICMP", 0, 20),
    ("192.168.1.15", "UDP", 53, 45),
    ("192.168.1.30", "TCP", 80, 210),
    ("192.168.1.10", "UDP", 53, 90)
};

// 2. Basic Statistics

int totalPackets = packets.Count;

double totalTraffic = packets.Sum(p => p.SizeKB);

double averagePacket = packets.Average(p => p.SizeKB);

int uniqueIPs = packets
    .Select(p => p.SourceIP)
    .Distinct()
    .Count();


// 3. Protocol Analytics

var protocolStats = packets
    .GroupBy(p => p.Protocol)
    .Select(g => new
    {
        Protocol = g.Key,
        Count = g.Count(),
        TotalKB = g.Sum(p => p.SizeKB)
    })
    .OrderByDescending(x => x.Count);

// 4. Traffic by Source IP
var ipStats = packets
    .GroupBy(p => p.SourceIP)
    .Select(g => new
    {
        IP = g.Key,
        PacketCount = g.Count(),
        TotalKB = g.Sum(p => p.SizeKB)
    })
    .OrderByDescending(x => x.TotalKB);

// 5. Top 3 Traffic Sources
var topSources = ipStats.Take(3);

// 6. High Traffic Packets
var highTraffic = packets
    .Where(p => p.SizeKB > 200)
    .OrderByDescending(p => p.SizeKB);


// =========================================
// DISPLAY ANALYTICS
// =========================================
Console.WriteLine("========== GENERAL STATISTICS ==========");

Console.WriteLine($"Total Packets   : {totalPackets}");
Console.WriteLine($"Unique IPs      : {uniqueIPs}");
Console.WriteLine($"Total Traffic   : {totalTraffic} KB");
Console.WriteLine($"Average Packet  : {averagePacket:F2} KB");

// Protocol Statistics
Console.WriteLine("\n========== PROTOCOL DISTRIBUTION ==========");

foreach (var item in protocolStats)
{
    Console.WriteLine(
        $"{item.Protocol,-6} : {item.Count} Packets | {item.TotalKB} KB"
    );
}

// IP Statistics
Console.WriteLine("\n========= Traffic By Source IP ==============");

foreach (var item in ipStats)
{
    Console.WriteLine(
        $"{item.IP,-15} : {item.TotalKB} KB ({item.PacketCount} Packets)"
    );
}

// Top Sources

Console.WriteLine("\n========== TOP 3 TRAFFIC SOURCES ==========");

int rank = 1;

foreach (var item in topSources)
{
    Console.WriteLine(
        $"{rank}. {item.IP} - {item.TotalKB} KB"
    );

    rank++;
}

// High Traffic
Console.WriteLine("\n========== HIGH TRAFFIC PACKETS ==========");

foreach (var packet in highTraffic)
{
    Console.WriteLine(
        $"{packet.SourceIP} | {packet.Protocol} | {packet.SizeKB} KB"
    );
}

Console.WriteLine("\n========== ANALYTICS COMPLETED ==========");