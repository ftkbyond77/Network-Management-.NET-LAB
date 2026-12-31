using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NetworkManagement.Application.Collection;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Infrastructure.NetworkCollectors.Processes;

/// <summary>
/// .NET lists connections without their programs, so this asks Windows itself
/// (GetExtendedTcpTable and GetExtendedUdpTable).
/// </summary>
[SupportedOSPlatform("windows")]
public partial class WindowsProcessLookup : IProcessLookup
{
    private const int IPv4 = 2, IPv6 = 23;
    private const int TcpTableOwnerPidAll = 5, UdpTableOwnerPid = 1;
    private const uint BufferTooSmall = 122;
    private const int MaxNameLength = 60;
    private static readonly TimeSpan Memory = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<(TransportProtocol, int), (string Name, long SeenAt)> _ports = new();
    private Dictionary<int, string?> _names = [];

    public string? Find(TransportProtocol protocol, int localPort) =>
        _ports.TryGetValue((protocol, localPort), out var entry) ? entry.Name : null;

    public void Refresh()
    {
        // Names are read once per program. Windows reuses ids, so ids that are gone are forgotten.
        var names = new Dictionary<int, string?>();
        var now = Stopwatch.GetTimestamp();

        // Position of the port and the process id in each kind of row, see iphlpapi.h.
        Read(TransportProtocol.Tcp, IPv4, rowSize: 24, portAt: 8, pidAt: 20);
        Read(TransportProtocol.Tcp, IPv6, rowSize: 56, portAt: 20, pidAt: 52);
        Read(TransportProtocol.Udp, IPv4, rowSize: 12, portAt: 4, pidAt: 8);
        Read(TransportProtocol.Udp, IPv6, rowSize: 28, portAt: 20, pidAt: 24);
        _names = names;

        foreach (var (key, entry) in _ports)
            if (Stopwatch.GetElapsedTime(entry.SeenAt, now) > Memory)
                _ports.TryRemove(key, out _);

        void Read(TransportProtocol protocol, int family, int rowSize, int portAt, int pidAt)
        {
            var table = GetTable(protocol, family);
            var count = table.Length < 4 ? 0 : Math.Min(BitConverter.ToInt32(table), (table.Length - 4) / rowSize);

            for (var i = 0; i < count; i++)
            {
                var row = table.AsSpan(4 + i * rowSize, rowSize);
                var port = (row[portAt] << 8) | row[portAt + 1];
                var pid = BitConverter.ToInt32(row[pidAt..]);

                // Closed connections that Windows still remembers belong to process 0.
                if (pid == 0) continue;

                if (!names.TryGetValue(pid, out var name))
                    names[pid] = name = _names.TryGetValue(pid, out var known) ? known : GetName(pid);

                if (name is not null)
                    _ports[(protocol, port)] = (name, now);
            }
        }
    }

    private static byte[] GetTable(TransportProtocol protocol, int family)
    {
        var size = 0;
        byte[] buffer = [];

        // The table can grow between asking for its size and reading it.
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var result = protocol == TransportProtocol.Tcp
                ? GetExtendedTcpTable(buffer, ref size, false, family, TcpTableOwnerPidAll, 0)
                : GetExtendedUdpTable(buffer, ref size, false, family, UdpTableOwnerPid, 0);

            if (result == 0) return buffer;
            if (result != BufferTooSmall) return [];
            buffer = new byte[size];
        }

        return [];
    }

    private static string? GetName(int pid)
    {
        try
        {
            using var process = Process.GetProcessById(pid);
            var name = process.ProcessName;
            return name.Length <= MaxNameLength ? name : name[..MaxNameLength];
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // It ended a moment ago.
            return null;
        }
    }

    [LibraryImport("iphlpapi.dll")]
    private static partial uint GetExtendedTcpTable(
        [Out] byte[] table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool order, int family, int tableClass, uint reserved);

    [LibraryImport("iphlpapi.dll")]
    private static partial uint GetExtendedUdpTable(
        [Out] byte[] table, ref int size, [MarshalAs(UnmanagedType.Bool)] bool order, int family, int tableClass, uint reserved);
}

/// <summary>For operating systems where programs are not looked up.</summary>
public class NoProcessLookup : IProcessLookup
{
    public void Refresh() { }
    public string? Find(TransportProtocol protocol, int localPort) => null;
}
