using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Gam3eya.API.Hubs;

/// <summary>
/// Server-to-client only: clients connect and listen for "notification"
/// events. There are deliberately NO client-callable methods, so the hub
/// exposes no input to validate or abuse - everything a client can do
/// (read, mark as read, ...) still goes through the normal REST endpoints
/// with their existing validation and authorization.
///
/// Each event is addressed to <c>Clients.User(userId)</c>; SignalR's default
/// user id is the NameIdentifier claim (the JWT "sub"), so a user only ever
/// receives their own notifications, on every tab/device they have open.
/// </summary>
[Authorize]
public sealed class NotificationHub : Hub
{
    public const string Path = "/hubs/notifications";
    public const string NotificationEvent = "notification";
}
