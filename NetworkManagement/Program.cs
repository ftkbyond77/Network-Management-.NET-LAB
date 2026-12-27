using NetworkManagement;

// ========================================
// NETWORK MANAGEMENT SYSTEM
// ========================================

Console.WriteLine("========== NETWORK TRAFFIC MONITOR ==========");

// Simulated Data

double upload = 120.5;
double download = 850.8;

int packetCount = 100;

// Process Data
double total = TrafficCalculator.CalculateTotal(
    upload,
    download
);

double average = TrafficCalculator.CalculateAverage(
    total,
    packetCount
);

string trafficLevel = TrafficCalculator.GetTrafficLevel(total);

// Display Results
Console.WriteLine($"Upload Traffic   : {upload} MB");
Console.WriteLine($"Download Traffic : {download} MB");
Console.WriteLine($"Total Traffic    : {total} MB");
Console.WriteLine($"Average Traffic  : {average} MB");
Console.WriteLine($"Traffic Level    : {trafficLevel}");

Console.WriteLine("========== END OF MONITOR ==========");

