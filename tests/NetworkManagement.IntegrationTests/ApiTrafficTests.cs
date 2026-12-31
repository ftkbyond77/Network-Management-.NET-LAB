using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using NetworkManagement.Application.Collectors;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Application.Realtime;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Application.Users;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ApiTrafficTests(ApiFixture api)
{
    private static CollectorHeartbeat Heartbeat(string name) => new(
        name, "test-pc", false, null, null, 0,
        [new("eth0", "Test adapter", ["10.0.0.5"], true)],
        [new("10.0.0.5", 50000, "203.0.113.1", 443, "Established")]);

    private static TrafficBatch Batch(string collector) => new()
    {
        BatchId = Guid.NewGuid(),
        CollectorName = collector,
        InterfaceName = "eth0",
        WindowStartUtc = DateTime.UtcNow.AddSeconds(-5),
        DurationMs = 5000,
        BytesIn = 1_000_000,
        BytesOut = 250_000,
        PacketsIn = 800,
        PacketsOut = 400,
        Protocols = [new(TransportProtocol.Tcp, 1200, 1_250_000)],
        Flows =
        [
            new("10.0.0.5", "203.0.113.1", 50000, 443, TransportProtocol.Tcp, true, 400, 250_000, 1, 0, 0,
                DateTime.UtcNow.AddSeconds(-5), DateTime.UtcNow, "browser", "www.example.com")
        ]
    };

    private async Task<CollectorInstruction> SendHeartbeatAsync(CollectorHeartbeat heartbeat)
    {
        var response = await api.CreateCollector().PostAsJsonAsync("api/v1/ingest/heartbeat", heartbeat, ApiFixture.Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CollectorInstruction>(ApiFixture.Json))!;
    }

    [Fact]
    public async Task An_operator_controls_a_collector_through_its_heartbeat()
    {
        (await SendHeartbeatAsync(Heartbeat("controlled"))).ShouldRun.Should().BeFalse("real capture waits for an operator");
        var op = await api.SignInAsync(UserRole.Operator);
        var collector = (await op.GetFromJsonAsync<List<CollectorView>>("api/v1/network/collectors", ApiFixture.Json))!
            .Single(c => c.Name == "controlled");

        (await op.PostAsJsonAsync($"api/v1/network/collectors/{collector.Id}/start", new StartCollectorRequest("nope", null)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await op.PostAsJsonAsync($"api/v1/network/collectors/{collector.Id}/start", new StartCollectorRequest("eth0", "tcp port 443")))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);

        (await SendHeartbeatAsync(Heartbeat("controlled"))).Should().Be(new CollectorInstruction(true, "eth0", "tcp port 443"));

        await op.PostAsync($"api/v1/network/collectors/{collector.Id}/stop", null);
        (await SendHeartbeatAsync(Heartbeat("controlled"))).ShouldRun.Should().BeFalse();
    }

    [Fact]
    public async Task Live_samples_reach_the_live_chart_but_not_the_database()
    {
        await SendHeartbeatAsync(Heartbeat("live"));
        var sample = LiveSample.From(Batch("live"), [new(DateTime.UtcNow, "10.0.0.5", 50000, "203.0.113.1", 443, TransportProtocol.Tcp, 1500, "ACK")]);
        var collector = api.CreateCollector();

        (await collector.PostAsJsonAsync("api/v1/ingest/live", sample, ApiFixture.Json)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await collector.PostAsJsonAsync("api/v1/ingest/live", sample with { DurationMs = 0 }, ApiFixture.Json)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await collector.PostAsJsonAsync("api/v1/ingest/live", sample with { CollectorName = "never seen" }, ApiFixture.Json)).StatusCode.Should().Be(HttpStatusCode.Conflict);

        var user = await api.SignInAsync();
        var id = (await user.GetFromJsonAsync<List<CollectorView>>("api/v1/network/collectors", ApiFixture.Json))!.Single(c => c.Name == "live").Id;
        var history = (await user.GetFromJsonAsync<List<LiveHistory>>("api/v1/bandwidth/live", ApiFixture.Json))!.Single(h => h.CollectorId == id);
        history.Points.Should().ContainSingle().Which.BitsInPerSecond.Should().Be(1_600_000);
        (await user.GetFromJsonAsync<TrafficOverview>($"api/v1/traffic/overview?collectorId={id}", ApiFixture.Json))!.Packets.Should().Be(0);
    }

    [Fact]
    public async Task Traffic_reaches_reports_and_open_dashboards()
    {
        await SendHeartbeatAsync(Heartbeat("pipeline"));
        var user = await api.SignInAsync();

        // The hub accepts the same login cookie as the API.
        var login = await api.CreateClient(new() { HandleCookies = false, BaseAddress = new Uri("https://localhost") })
            .PostAsJsonAsync("api/v1/auth/login", new LoginRequest("admin", ApiFixture.AdminPassword));
        var cookie = login.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        var received = new TaskCompletionSource<TrafficNotice>();
        await using var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(api.Server.BaseAddress, "hubs/dashboard"), options =>
            {
                options.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.Headers.Add("Cookie", cookie);
            })
            .Build();
        hub.On<TrafficNotice>(RealtimeMessages.Traffic, notice => received.TrySetResult(notice));
        await hub.StartAsync();

        var batch = Batch("pipeline");
        var collector = api.CreateCollector();
        (await collector.PostAsJsonAsync("api/v1/ingest/traffic", batch, ApiFixture.Json)).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await collector.PostAsJsonAsync("api/v1/ingest/traffic", batch, ApiFixture.Json)).StatusCode.Should().Be(HttpStatusCode.OK);

        var notice = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        notice.BitsInPerSecond.Should().Be(1_600_000);

        var query = $"collectorId={notice.CollectorId}&minutes=5";
        var overview = await user.GetFromJsonAsync<TrafficOverview>($"api/v1/traffic/overview?{query}", ApiFixture.Json);
        overview!.Bytes.Should().Be(1_250_000);
        var active = await user.GetFromJsonAsync<PagedResult<ConnectionRow>>($"api/v1/connections/active?{query}", ApiFixture.Json);
        active!.Items.Should().ContainSingle().Which.Should().Match<ConnectionRow>(c => c.ServerPort == 443 && c.Process == "browser" && c.ServerName == "www.example.com");
        (await user.GetFromJsonAsync<List<ProcessUsage>>($"api/v1/traffic/top-programs?{query}", ApiFixture.Json))
            .Should().ContainSingle().Which.Should().Be(new ProcessUsage("browser", 0, 250_000, 400));
        (await user.GetStringAsync("api/v1/connections/sockets")).Should().Contain("Established");

        foreach (var path in new[]
                 {
                     "traffic/protocols", "traffic/top-talkers", "traffic/top-destinations", "traffic/top-ports", "traffic/dns",
                     "traffic/packet-sizes", "traffic/history", "traffic/flows", "bandwidth/current", "bandwidth/history",
                     "connections/history", "connections/frequency", "network/interfaces", "system/health", "system/metrics"
                 })
            (await user.GetAsync($"api/v1/{path}?{query}")).StatusCode.Should().Be(HttpStatusCode.OK, path);
    }

    [Fact]
    public async Task Bad_batches_are_refused()
    {
        await SendHeartbeatAsync(Heartbeat("strict"));
        var good = Batch("strict");
        TrafficBatch[] bad =
        [
            good with { DurationMs = 0 },
            good with { BytesIn = -1 },
            good with { WindowStartUtc = DateTime.UtcNow.AddDays(-30) },
            good with { Flows = [good.Flows[0] with { SourceIp = "<script>" }] },
            good with { Flows = [good.Flows[0] with { DestinationPort = 70000 }] }
        ];

        foreach (var batch in bad)
            (await api.CreateCollector().PostAsJsonAsync("api/v1/ingest/traffic", batch, ApiFixture.Json))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
