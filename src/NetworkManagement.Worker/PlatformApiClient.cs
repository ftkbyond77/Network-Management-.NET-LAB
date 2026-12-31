using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using NetworkManagement.Application.Contracts;

namespace NetworkManagement.Worker;

public class PlatformApiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<CollectorInstruction> SendHeartbeatAsync(
        CollectorHeartbeat heartbeat, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync(
            "api/v1/ingest/heartbeat", heartbeat, Json, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<CollectorInstruction>(Json, cancellationToken)
            ?? throw new InvalidOperationException("The API returned an empty instruction.");
    }

    /// <returns>False when the API says the batch is invalid, so sending it again cannot help.</returns>
    public async Task<bool> SendBatchAsync(TrafficBatch batch, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync(
            "api/v1/ingest/traffic", batch, Json, cancellationToken);

        if (response.StatusCode == HttpStatusCode.BadRequest)
            return false;

        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task SendLiveAsync(LiveSample sample, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsJsonAsync("api/v1/ingest/live", sample, Json, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
