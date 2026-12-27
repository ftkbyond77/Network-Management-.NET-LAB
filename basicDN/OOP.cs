#:include Models/NetworkPacket.cs

using basicDN.Models;


// No Constructor
// NetworkPacket packet = new NetworkPacket();

// packet.SourceIP = "192.168.1.10";
// packet.Protocol = "TCP";
// packet.DestinationPort = 443;
// packet.SizeKB = 120;

// Console.WriteLine(packet.SourceIP);
// Console.WriteLine(packet.Protocol);
// Console.WriteLine(packet.SizeKB);

// With Constructor
NetworkPacket packet = new NetworkPacket(
    "192.168.1.10",
    "TCP",
    443,
    120
);