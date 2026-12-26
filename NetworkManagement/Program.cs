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


Console.WriteLine("================================");
string deviceName = "Local PC";
string localIP = "192.168.1.100";
string protocol = "TCP";
int port = 443;

Console.WriteLine($"Device   : {deviceName}");
Console.WriteLine($"Local IP : {localIP}");
Console.WriteLine($"Protocol : {protocol}");
Console.WriteLine($"Port     : {port}");


double uploadMB = 120.5;
double downloadMB = 850.8;

double totalTraffic = uploadMB + downloadMB;

Console.WriteLine($"Upload   : {uploadMB} MB");
Console.WriteLine($"Download : {downloadMB} MB");
Console.WriteLine($"Total Traffic : {totalTraffic} MB");



