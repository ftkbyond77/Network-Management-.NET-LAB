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