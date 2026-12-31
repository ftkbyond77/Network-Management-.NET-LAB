using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using DnsClient;
using DnsClient.Protocol;
using NetworkManagement.Application.Collectors;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.Infrastructure.SecurityTesting;

public class PingTest : INetworkTest
{
    public SecurityTestType Type => SecurityTestType.Ping;
    public bool NeedsPermission => false;
    public bool IsAvailableFor(TestTarget target) => true;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        var times = await ProbeTools.PingAsync(context, count: 4, pause: TimeSpan.FromSeconds(1), cancellationToken);

        return times.Count > 0
            ? $"{times.Count} of 4 pings were answered, {times.Average():F1} ms on average."
            : throw new TestFailedException("No ping was answered. The target may be down or may ignore ping.");
    }
}

public class LatencyTest : INetworkTest
{
    private const int Count = 20;

    public SecurityTestType Type => SecurityTestType.Latency;
    public bool NeedsPermission => true;
    public bool IsAvailableFor(TestTarget target) => true;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        var times = await ProbeTools.PingAsync(context, Count, TimeSpan.FromMilliseconds(250), cancellationToken);
        if (times.Count == 0)
            throw new TestFailedException("No ping was answered, so latency cannot be measured.");

        var jitter = times.Zip(times.Skip(1), (a, b) => Math.Abs(a - b)).DefaultIfEmpty().Average();
        times.Sort();
        await context.ReportAsync("Range", true, null,
            $"Fastest {times[0]:F0} ms, 95% within {times[(int)Math.Ceiling(times.Count * 0.95) - 1]:F0} ms, slowest {times[^1]:F0} ms",
            "Jitter is the change from one answer to the next. Calls and games suffer above about 30 ms.");

        return $"Median {times[times.Count / 2]:F1} ms, slowest {times[^1]:F1} ms, jitter {jitter:F1} ms, "
               + $"{100.0 * (Count - times.Count) / Count:F0}% lost.";
    }
}

public class TcpConnectionTest : INetworkTest
{
    public SecurityTestType Type => SecurityTestType.TcpConnection;
    public bool NeedsPermission => true;
    public bool IsAvailableFor(TestTarget target) => target.Ports.Count > 0;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        var port = context.Target.Ports[0];
        var (isOpen, ms, detail) = await ProbeTools.ConnectAsync(context.Address, port, cancellationToken);
        await context.ReportAsync($"Connect to port {port}", isOpen, ms, detail);

        return isOpen
            ? $"Port {port} accepted the connection in {ms:F1} ms."
            : throw new TestFailedException($"Port {port}: {detail}");
    }
}

/// <summary>Checks only the ports listed for the target, one at a time.</summary>
public class PortReachabilityTest : INetworkTest
{
    public SecurityTestType Type => SecurityTestType.PortReachability;
    public bool NeedsPermission => true;
    public bool IsAvailableFor(TestTarget target) => target.Ports.Count > 0;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        var open = 0;

        foreach (var port in context.Target.Ports)
        {
            var (isOpen, ms, detail) = await ProbeTools.ConnectAsync(context.Address, port, cancellationToken);
            var service = WellKnownPorts.Find(port);
            await context.ReportAsync($"Port {port}{(service is null ? "" : $" ({service})")}", isOpen, ms, detail,
                isOpen ? "A program accepts connections here. Close the port if nobody needs it." : null);
            if (isOpen) open++;
            await Task.Delay(1000 / context.Options.MaxRequestsPerSecond, cancellationToken);
        }

        return open > 0
            ? $"{open} of {context.Target.Ports.Count} ports are open."
            : throw new TestFailedException("None of the listed ports is open.");
    }
}

public class DnsResolutionTest(ILookupClient dns) : INetworkTest
{
    public SecurityTestType Type => SecurityTestType.DnsResolution;
    public bool NeedsPermission => false;
    public bool IsAvailableFor(TestTarget target) => !IPAddress.TryParse(target.Host, out _);

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        var clock = Stopwatch.StartNew();
        var addresses = await Dns.GetHostAddressesAsync(context.Target.Host, cancellationToken);
        var ms = clock.Elapsed.TotalMilliseconds;

        foreach (var address in addresses)
            await context.ReportAsync(
                address.AddressFamily == AddressFamily.InterNetworkV6 ? "IPv6 address" : "IPv4 address", true, null, address.ToString());

        // Names without a dot exist only inside this network and have no records.
        if (context.Target.Host.Contains('.'))
            await ReportRecordsAsync(context, cancellationToken);

        return $"{context.Target.Host} has {addresses.Length} address(es), found in {ms:F1} ms.";
    }

    private async Task ReportRecordsAsync(TestContext context, CancellationToken cancellationToken)
    {
        var host = context.Target.Host;
        var nameServers = await ReadAsync<NsRecord>(host, QueryType.NS, r => r.NSDName);
        var mailServers = await ReadAsync<MxRecord>(host, QueryType.MX, r => r.Exchange == "." ? "This domain accepts no e-mail" : $"{r.Preference} {r.Exchange}");
        var issuers = await ReadAsync<CaaRecord>(host, QueryType.CAA, r => $"{r.Tag} {r.Value}");

        await ShowAsync("Name servers", nameServers, "These servers answer for the domain. Two or more keep it reachable when one fails.");
        await ShowAsync("Mail servers", mailServers, "Where e-mail for this domain is delivered.");
        await ShowAsync("Certificate issuers (CAA)", issuers, "Limits which authorities may issue certificates for the domain.");

        if (mailServers.Count == 0) return;

        var spf = (await ReadAsync<TxtRecord>(host, QueryType.TXT, r => string.Concat(r.Text))).Find(t => t.StartsWith("v=spf1", StringComparison.Ordinal));
        var dmarc = (await ReadAsync<TxtRecord>($"_dmarc.{host}", QueryType.TXT, r => string.Concat(r.Text))).Find(t => t.StartsWith("v=DMARC1", StringComparison.Ordinal));
        await context.ReportAsync("E-mail senders (SPF)", spf is not null, null, spf ?? "Missing", "Lists the servers that may send e-mail in the name of this domain.");
        await context.ReportAsync("Forged e-mail (DMARC)", dmarc is not null, null, dmarc ?? "Missing", "Tells mail servers what to do with e-mail that only pretends to come from this domain.");

        async Task<List<string>> ReadAsync<T>(string name, QueryType type, Func<T, string> text) where T : DnsResourceRecord =>
            (await dns.QueryAsync(name, type, cancellationToken: cancellationToken)).Answers.OfType<T>().Select(text).ToList();

        // Having none is normal for a name such as www.example.com, so it is not an error.
        Task ShowAsync(string step, List<string> values, string advice) =>
            context.ReportAsync(step, true, null, values.Count == 0 ? "None for this name" : string.Join(", ", values), advice);
    }
}

public class HttpAvailabilityTest : INetworkTest
{
    public SecurityTestType Type => SecurityTestType.HttpAvailability;
    public bool NeedsPermission => false;
    public bool IsAvailableFor(TestTarget target) => target.HttpUrl is not null;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        using var http = ProbeTools.CreateHttpClient(context.Address);
        var clock = Stopwatch.StartNew();
        using var response = await http.GetAsync(
            context.Target.HttpUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var ms = clock.Elapsed.TotalMilliseconds;
        var status = $"HTTP {(int)response.StatusCode} {response.ReasonPhrase}";

        // A redirect is a normal answer, for example from the start page to a language.
        var isAvailable = (int)response.StatusCode < 400;

        await context.ReportAsync("Answer", isAvailable, ms, status, "Time until the first part of the answer, connection included.");
        await context.ReportAsync("Protocol", true, null,
            $"HTTP/{response.Version}, {response.Content.Headers.ContentType?.MediaType ?? "no content type"}"
            + (response.Content.Headers.ContentLength is { } length ? $", {length} bytes" : ""));
        if (response.Headers.Location is { } location)
            await context.ReportAsync("Leads to", true, null, location.ToString(), "Redirects are not followed, because they may lead to another owner.");

        return isAvailable
            ? $"{status} in {ms:F0} ms."
            : throw new TestFailedException($"The server answered {status}.");
    }
}

public class ThroughputTest : INetworkTest
{
    private const long MaxBytes = 100_000_000;
    private static readonly TimeSpan MaxTime = TimeSpan.FromSeconds(10);

    public SecurityTestType Type => SecurityTestType.Throughput;
    public bool NeedsPermission => true;
    public bool IsAvailableFor(TestTarget target) => target.DownloadUrl is not null;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        using var http = ProbeTools.CreateHttpClient(context.Address);
        var buffer = new byte[81_920];
        long bytes = 0;
        var clock = Stopwatch.StartNew();
        var nextReport = TimeSpan.FromSeconds(1);

        while (clock.Elapsed < MaxTime && bytes < MaxBytes)
        {
            using var response = await http.GetAsync(
                context.Target.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
            var before = bytes;
            int read;

            while (clock.Elapsed < MaxTime && bytes < MaxBytes
                   && (read = await body.ReadAsync(buffer, cancellationToken)) > 0)
            {
                bytes += read;
                if (clock.Elapsed < nextReport) continue;

                await context.ReportAsync("Download", true, clock.Elapsed.TotalMilliseconds, $"{bytes / 1e6:F1} MB received");
                nextReport += TimeSpan.FromSeconds(1);
            }

            if (bytes == before)
                throw new TestFailedException("The download is empty.");
        }

        return $"{bytes * 8 / clock.Elapsed.TotalSeconds / 1e6:F1} Mbit/s "
               + $"({bytes / 1e6:F1} MB in {clock.Elapsed.TotalSeconds:F1} s).";
    }
}

/// <summary>A small, steady stream of connections so the dashboards have something to show.</summary>
public class TrafficGenerationTest : INetworkTest
{
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(15);

    public SecurityTestType Type => SecurityTestType.TrafficGeneration;
    public bool NeedsPermission => true;
    public bool IsAvailableFor(TestTarget target) => target.HttpUrl is not null;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        using var http = ProbeTools.CreateHttpClient(context.Address);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1.0 / context.Options.MaxRequestsPerSecond));
        var clock = Stopwatch.StartNew();
        int sent = 0, failed = 0;
        long bytes = 0;

        while (clock.Elapsed < Duration && await timer.WaitForNextTickAsync(cancellationToken))
        {
            try
            {
                bytes += (await http.GetByteArrayAsync(context.Target.HttpUrl, cancellationToken)).Length;
            }
            catch (HttpRequestException)
            {
                failed++;
            }

            if (++sent % (context.Options.MaxRequestsPerSecond * 3) == 0)
                await context.ReportAsync("Requests", failed == 0, clock.Elapsed.TotalMilliseconds, $"{sent} sent, {failed} failed");
        }

        return failed < sent
            ? $"Sent {sent} requests in {clock.Elapsed.TotalSeconds:F0} s, {failed} failed, {bytes / 1000.0:F0} kB received."
            : throw new TestFailedException("Every request failed.");
    }
}

/// <summary>Checks that packets really arrive, not only that a collector says it is running.</summary>
public class PacketCaptureTest(ICollectorService collectors, ITrafficQueries traffic) : INetworkTest
{
    public SecurityTestType Type => SecurityTestType.PacketCapture;
    public bool NeedsPermission => false;
    public bool IsAvailableFor(TestTarget target) => true;

    public async Task<string> RunAsync(TestContext context, CancellationToken cancellationToken)
    {
        var running = (await collectors.GetAllAsync(cancellationToken)).Where(c => c.IsRunning).ToList();
        if (running.Count == 0)
            throw new TestFailedException("No collector is capturing. Start one on the Network interfaces page.");

        var now = DateTime.UtcNow;
        long packets = 0;

        foreach (var collector in running)
        {
            var seen = (await traffic.GetOverviewAsync(new(now.AddMinutes(-1), now, collector.Id), cancellationToken)).Packets;
            packets += seen;
            await context.ReportAsync(
                collector.Name, seen > 0, null,
                $"{seen} packets in the last minute");
        }

        return packets > 0
            ? $"{packets} packets arrived from {running.Count} collector(s) in the last minute."
            : throw new TestFailedException("Collectors are running but no packets arrived in the last minute.");
    }
}

internal static class ProbeTools
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public static async Task<List<double>> PingAsync(
        TestContext context, int count, TimeSpan pause, CancellationToken cancellationToken)
    {
        var times = new List<double>();

        for (var i = 1; i <= count; i++)
        {
            using var ping = new Ping();
            var reply = await ping.SendPingAsync(context.Address, Timeout, cancellationToken: cancellationToken)
                .WaitAsync(cancellationToken);
            var answered = reply.Status == IPStatus.Success;
            if (answered) times.Add(reply.RoundtripTime);

            await context.ReportAsync($"Ping {i}", answered, answered ? reply.RoundtripTime : null, reply.Status.ToString());
            if (i < count) await Task.Delay(pause, cancellationToken);
        }

        return times;
    }

    public static async Task<(bool IsOpen, double? Ms, string Detail)> ConnectAsync(
        IPAddress address, int port, CancellationToken cancellationToken)
    {
        using var client = new TcpClient(address.AddressFamily);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(Timeout);
        var clock = Stopwatch.StartNew();

        try
        {
            await client.ConnectAsync(address, port, limit.Token);
            return (true, clock.Elapsed.TotalMilliseconds, "Open");
        }
        catch (SocketException ex)
        {
            return (false, null, ex.SocketErrorCode == SocketError.ConnectionRefused ? "Closed" : ex.SocketErrorCode.ToString());
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (false, null, "No answer, possibly blocked by a firewall");
        }
    }

    /// <summary>
    /// Connects only to the address that was checked. Looking the name up again,
    /// or following a redirect, could lead somewhere that is not allowed.
    /// </summary>
    public static HttpClient CreateHttpClient(IPAddress address) =>
        new(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            ConnectCallback = async (connection, cancellationToken) =>
            {
                var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(address, connection.DnsEndPoint.Port, cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        })
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
}
