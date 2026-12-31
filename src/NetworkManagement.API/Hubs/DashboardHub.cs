using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using NetworkManagement.Application.Realtime;

namespace NetworkManagement.API.Hubs;

/// <summary>One-way: the server sends updates, browsers only listen.</summary>
[Authorize]
public class DashboardHub : Hub;

public class SignalRNotifier(IHubContext<DashboardHub> hub) : IRealtimeNotifier
{
    public Task SendAsync(string message, object content, CancellationToken cancellationToken) =>
        hub.Clients.All.SendAsync(message, content, cancellationToken);
}
