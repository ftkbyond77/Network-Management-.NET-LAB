// #:include Models/*.cs

using NetworkManagement.Interfaces;
using NetworkManagement.Models;
using NetworkManagement.Services;

Console.WriteLine("========== NETWORK ANALYTICS v3 ==========\n");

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


// 2. Create Analyzer
IPacketAnalyzer analyzer = new PacketAnalyzer();


// 3. Analyze Traffic
double totalTraffic = analyzer.CalculateTotalTraffic(packets);

double averagePacket = analyzer.CalculateAveragePacketSize(packets);

int uniqueIPs = analyzer.CountUniqueIPs(packets);


// 4. Display Results
Console.WriteLine($"Total Packets   : {packets.Count}");
Console.WriteLine($"Unique IPs      : {uniqueIPs}");
Console.WriteLine($"Total Traffic   : {totalTraffic} KB");
Console.WriteLine($"Average Packet  : {averagePacket:F2} KB");