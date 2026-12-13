using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace CampusPret.ApiService.Realtime;

[AllowAnonymous]
public sealed class InventoryHub : Hub { }
