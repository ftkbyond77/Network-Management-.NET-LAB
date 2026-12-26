Console.WriteLine("Hello, World!");

Console.WriteLine("================================");
Console.WriteLine("Network Management Application");
Console.WriteLine("================================");

string systemName = "Network Monitor";
string version = "1.0.0";

Console.WriteLine($"System  : {systemName}");
Console.WriteLine($"Version : {version}");
Console.WriteLine($"Status : Running");

Console.WriteLine("================================");

Console.WriteLine("Initializing Network Monitoring....");

Console.WriteLine("System Ready!");


// ====================================
// NETWORK MANAGEMENT SYSTEM
// Traffic Monitor v1.0
// ====================================


Console.WriteLine("========== TRAFFIC MONITOR ==========\n");

// 1. Simulated Network Data
string[] sourceIPs =
{
    "192.168.1.10",
    "192.168.1.15",
    "192.168.1.20",
    "192.168.1.30"
};

string[] protocols =
{
    "TCP",
    "UDP",
    "TCP",
    "UDP"
};

int[] ports =
{
    443,
    53,
    80,
    443
};

double[] packetSizesKB =
{
    120,
    12,
    250,
    80
};


// 2. Initialize Statistics
int tcpCount = 0;
int udpCount = 0;

double totalTraffic = 0;

// 3. Process Network Packets
for (int i = 0; i < sourceIPs.Length; i++)
{
    string protocol = protocols[i];

    // Classify Protocol
    if (protocol == "TCP")
    {
        tcpCount++;
    }
    else if (protocol == "UDP")
    {
        udpCount++;
    }

    // Calculate Traffic

    totalTraffic += packetSizesKB[i];

    // Display Packet Information

    Console.WriteLine(
        $"[{i + 1}] {protocol, -4} " +
        $"{sourceIPs[i],-15} " +
        $"{ports[i],-5} " +
        $"{packetSizesKB[i]} KB"
    );
}

// 4. Display Summary
Console.WriteLine("\n========== SUMMARY ==========");

Console.WriteLine($"Total Packets : {sourceIPs.Length}");
Console.WriteLine($"TCP Packets   : {tcpCount}");
Console.WriteLine($"UDP Packets  : {udpCount}");
Console.WriteLine($"Total Traffic : {totalTraffic} KB");

Console.WriteLine("================================");