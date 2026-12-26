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

