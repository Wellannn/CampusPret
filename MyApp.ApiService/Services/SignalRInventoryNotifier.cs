using CampusPret.ApiService.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace CampusPret.ApiService.Services;

public sealed class SignalRInventoryNotifier(IHubContext<InventoryHub> hub) : IInventoryNotifier
{
    public Task NotifyChangedAsync(CancellationToken ct) =>
        hub.Clients.All.SendAsync("InventoryChanged", ct);
}
