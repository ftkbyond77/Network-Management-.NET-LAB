using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using NetworkManagement.Application.Anomalies;
using NetworkManagement.Application.Contracts;
using NetworkManagement.Application.SecurityTesting;
using NetworkManagement.Application.Traffic;
using NetworkManagement.Domain.Entities;
using NetworkManagement.Domain.Enums;

namespace NetworkManagement.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ApiLabTests(ApiFixture api)
{
    private static async Task<SecurityTest> StartAsync(HttpClient user, string target, SecurityTestType type)
    {
        var response = await user.PostAsJsonAsync("api/v1/security/scans", new StartTestRequest(target, type), ApiFixture.Json);
        response.StatusCode.Should().Be(HttpStatusCode.Accepted);
        return (await response.Content.ReadFromJsonAsync<SecurityTest>(ApiFixture.Json))!;
    }

    private static async Task<SecurityTest> WaitAsync(HttpClient user, int id)
    {
        for (var i = 0; i < 300; i++)
        {
            var test = await user.GetFromJsonAsync<SecurityTest>($"api/v1/security/scans/{id}", ApiFixture.Json);
            if (test!.FinishedUtc is not null) return test;
            await Task.Delay(100);
        }
        throw new TimeoutException($"Test {id} did not finish.");
    }

    [Theory]
    [InlineData(SecurityTestType.Ping, "4 of 4")]
    [InlineData(SecurityTestType.TcpConnection, "accepted")]
    [InlineData(SecurityTestType.PortReachability, "1 of 2 ports are open")]
    [InlineData(SecurityTestType.DnsResolution, "address(es)")]
    [InlineData(SecurityTestType.HttpAvailability, "HTTP 200")]
    [InlineData(SecurityTestType.SecurityHeaders, "protections are in place")]
    [InlineData(SecurityTestType.Throughput, "Mbit/s")]
    public async Task Tests_measure_the_lab_server(SecurityTestType type, string summary)
    {
        var user = await api.SignInAsync(UserRole.Operator);
        var test = await WaitAsync(user, (await StartAsync(user, "Lab", type)).Id);

        test.Summary.Should().Contain(summary);
        test.Status.Should().Be(SecurityTestStatus.Passed);
        test.TargetAddress.Should().Be("127.0.0.1");
        test.RequestedBy.Should().StartWith("Operator");

        var report = await user.GetAsync($"api/v1/security/scans/{test.Id}/report");
        report.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        (await report.Content.ReadAsStringAsync()).Should().Contain("\"Passed\"");
    }

    [Theory]
    [InlineData(SecurityTestType.Ping)]
    [InlineData(SecurityTestType.HttpAvailability)]
    public async Task An_address_outside_the_allowed_networks_is_refused(SecurityTestType type)
    {
        var user = await api.SignInAsync(UserRole.Operator);
        var test = await WaitAsync(user, (await StartAsync(user, "Outside", type)).Id);

        test.Status.Should().Be(SecurityTestStatus.Failed);
        test.Summary.Should().StartWith("Refused");
        test.Results.Should().BeEmpty("nothing may be sent");
    }

    [Fact]
    public async Task Unknown_targets_and_viewers_are_refused()
    {
        var user = await api.SignInAsync(UserRole.Operator);
        (await user.PostAsJsonAsync("api/v1/security/scans", new StartTestRequest("8.8.8.8", SecurityTestType.Ping), ApiFixture.Json))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);

        var viewer = await api.SignInAsync(UserRole.Viewer);
        (await viewer.PostAsJsonAsync("api/v1/security/scans", new StartTestRequest("Lab", SecurityTestType.Ping), ApiFixture.Json))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_running_test_can_be_cancelled()
    {
        var user = await api.SignInAsync(UserRole.Operator);
        var id = (await StartAsync(user, "Lab", SecurityTestType.TrafficGeneration)).Id;
        await Task.Delay(500);

        (await user.PostAsync($"api/v1/security/scans/{id}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.Accepted);

        (await WaitAsync(user, id)).Status.Should().Be(SecurityTestStatus.Cancelled);
        (await user.PostAsync($"api/v1/security/scans/{id}/cancel", null)).StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task A_port_scan_in_the_traffic_becomes_one_anomaly()
    {
        var collector = api.CreateCollector();
        (await collector.PostAsJsonAsync("api/v1/ingest/heartbeat", new CollectorHeartbeat(
            "scanned", "pc", true, "eth0", null, 0, [new("eth0", "x", [], true)], []), ApiFixture.Json))
            .EnsureSuccessStatusCode();
        var now = DateTime.UtcNow;
        (await collector.PostAsJsonAsync("api/v1/ingest/traffic", new TrafficBatch
        {
            BatchId = Guid.NewGuid(),
            CollectorName = "scanned",
            InterfaceName = "eth0",
            WindowStartUtc = now.AddSeconds(-2),
            DurationMs = 2000,
            PacketsIn = 40,
            BytesIn = 2400,
            Flows = Enumerable.Range(1, 40).Select(port => new FlowRecord(
                "10.66.0.66", "10.66.0.1", 40000, port, TransportProtocol.Tcp, false, 1, 60, 1, 0, 0, now, now)).ToList()
        }, ApiFixture.Json)).EnsureSuccessStatusCode();

        // The background monitor may have found it already; running it again must not repeat it.
        for (var i = 0; i < 2; i++)
        {
            await using var scope = api.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAnomalyService>().AnalyzeAsync(CancellationToken.None);
        }

        var user = await api.SignInAsync(UserRole.Operator);
        var found = await user.GetFromJsonAsync<PagedResult<AnomalyEvent>>("api/v1/anomalies?type=PortScan&onlyOpen=true", ApiFixture.Json);
        var anomaly = found!.Items.Should().ContainSingle(a => a.SourceIp == "10.66.0.66").Subject;
        anomaly.Value.Should().Be(40);
        anomaly.Explanation.Should().Contain("looks like a port scan");

        (await user.PostAsync($"api/v1/anomalies/{anomaly.Id}/acknowledge", null)).EnsureSuccessStatusCode();
        (await user.GetFromJsonAsync<AnomalyEvent>($"api/v1/anomalies/{anomaly.Id}", ApiFixture.Json))!
            .AcknowledgedBy.Should().StartWith("Operator");
        (await user.GetAsync("api/v1/dashboard/summary")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
