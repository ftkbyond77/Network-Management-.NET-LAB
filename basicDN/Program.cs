Console.WriteLine("Hello, World!");


// Data Types
    // string protocol = "TCP";
    // string sourceIP = "192.168.1.10";

    // int port = 443;
    // int packetCount = 100;

    // double bandwidth = 120.50;

    // bool isConnected = true;



// Conditions -- IF/ELSE
string protocol = "TCP";

if (protocol == "TCP")
{
    Console.WriteLine("TCP Traffic Detected");
}
else if (protocol == "UDP")
{
    Console.WriteLine("UDP Traffic Detected");
}
else
{
    Console.WriteLine("Unknown Protocol");
}

double trafficMB = 850.5;

if (trafficMB > 1000)
{
    Console.WriteLine("High Traffic");
}
else if (trafficMB > 500 )
{
    Console.WriteLine("Medium Traffic");
}
else
{
    Console.WriteLine("Low Traffic");
}


// Loops -- For / Foreach

// For Loop
for (int i = 1; i <= 5; i++)
{
    Console.WriteLine($"Packet #{i}");
}

// Foreach Loop
string[] protocols_sam = 
{
    "TCP",
    "UDP",
    "TCP",
    "ICMP"
};

foreach (string pt in protocols_sam)
{
    Console.WriteLine(pt);
}


// ---------------------------------------
// Methods, Functions & Code Organization

void StartNetworkMonitor()
{
    Console.WriteLine("Starting Network Monitor...");
    Console.WriteLine("Initializing Network...");
    Console.WriteLine("System Ready !");
}

// Call Method
StartNetworkMonitor();


// Parameters & Arguments
void DisplayDevice(string deviceName, string ipAddress)
{
    Console.WriteLine($"Device  : {deviceName}");
    Console.WriteLine($"IP Addr : {ipAddress}");
}

// Call Method with Arguments
DisplayDevice("PC-01", "192.168.1.10");
DisplayDevice("Server-01", "192.168.1.100");



// Return Values
double CalculateTotalTraffic(double upload, double download)
{
    double total = upload + download;
    return total;
}

// Call Method and Store Return Value
double result = CalculateTotalTraffic(120.5, 850.8);

Console.WriteLine($"Total Traffic : {result} MB");


// Method Overloading
// double CalculateTraffic(double upload, double download)
// {
//     return upload + download;
// }

// double CalculateTraffic(double upload, double download, double backup)
// {
//     return upload + download + backup;
// }

// Console.WriteLine(CalculateTraffic(100, 200));
// Console.WriteLine(CalculateTraffic(100, 200, 50));


// Vatiable Scope
void CalculateTraffic()
{
    double upload = 100;
    double download = 200;

    double total = upload + download;

    Console.WriteLine(total);
}

CalculateTraffic();


// Collections & LINQ in C#

// Lesson 3: Collections
// 1. List -- Dynamic Collection
List<string> protocols = new List<string>();

protocols.Add("TCP");
protocols.Add("UDP");
protocols.Add("ICMP");

protocols.Add("TCP");

foreach (string pt in protocols)
{
    Console.WriteLine(pt);
}


List<int> packetSizes = new List<int>();

packetSizes.Add(120);
packetSizes.Add(250);
packetSizes.Add(80);

Console.WriteLine(packetSizes.Count);

packetSizes.Remove(250);

Console.WriteLine(packetSizes.Count);


// 2. Dictionary -- Key-Value Collection
Dictionary<string, double> trafficByIP = new Dictionary<string, double>();

trafficByIP.Add("192.168.1.10", 850);
trafficByIP.Add("192.168.1.20", 620);
trafficByIP.Add("192.168.1.30", 410);

Console.WriteLine(trafficByIP["192.168.1.10"]);

foreach (var item in trafficByIP)
{
    Console.WriteLine($"{item.Key} : {item.Value} MB");
}


// 3. HashSet -- Unique Values
HashSet<string> uniqueIPs = new HashSet<string>();

uniqueIPs.Add("192.168.1.10");
uniqueIPs.Add("192.168.1.20");
uniqueIPs.Add("192.168.1.10");
uniqueIPs.Add("192.168.1.30");

Console.WriteLine($"Unique IPs: {uniqueIPs.Count}");


// Lesson 4: L0INQ & Data Analytics
// LINQ --> Language Integrated Query (Feel like SQL in Python)

// Traditional
List<int> traffic = new List<int>
{
    100, 250, 50, 800, 120, 450, 900
};


foreach (int value in traffic)
{
    if (value > 200)
    {
        Console.WriteLine(value);
    }
}

// LINQ
// Where
var hTraffic = traffic
    .Where(x => x > 200);

Console.WriteLine("Where Condition Example");

foreach (var value in hTraffic)
{
    Console.WriteLine(value);
}

// SELECT - Transform Data
List<int> packets = new List<int>
{
    100, 200, 300
};

var sPacket = packets.Select(x => x * 2);

Console.WriteLine("Select Transform Data Example");

foreach (var item in sPacket)
{
    Console.WriteLine(item);
}


// OrderBy - Sort Data
List<int> trafficOrder = new List<int>
{
    500, 100, 900, 300, 200
};

var rTrafficOrder = traffic.OrderByDescending(x => x);

Console.WriteLine("OrderBy Condition (DESC) Example");

foreach (var item in rTrafficOrder)
{
    Console.WriteLine(item);
}


// GroupBy -- Group Data
List<string> protocolsGroup = new List<string>
{
    "TCP",
    "UDP",
    "TCP",
    "ICMP",
    "UDP",
    "TCP"
};

var rProtocolsGroup = protocolsGroup.GroupBy(x => x);

Console.WriteLine("GroupBy Condition Example");

foreach (var group in rProtocolsGroup)
{
    Console.WriteLine($"{group.Key}: {group.Count()}");
}


// Aggregation
List<double> aggTraffic = new List<double>
{
    120, 250, 80, 300, 150
};

Console.WriteLine($"Total: {aggTraffic.Sum()} KB");
Console.WriteLine($"Average: {aggTraffic.Average()} KB");
Console.WriteLine($"Maximum: {aggTraffic.Max()} KB");
Console.WriteLine($"Minimum: {aggTraffic.Min()} KB");
Console.WriteLine($"Count: {aggTraffic.Count}");

