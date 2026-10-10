using Gam3eya.Application.Common.Interfaces;
using Microsoft.AspNetCore.SignalR;

namespace Gam3eya.API.Hubs;

public sealed class SignalRNotificationPublisher : IRealtimeNotificationPublisher
{
    private readonly IHubContext<NotificationHub> _hub;

    public SignalRNotificationPublisher(IHubContext<NotificationHub> hub)
    {
        _hub = hub;
    }

    public async Task PublishAsync(
        IReadOnlyList<RealtimeNotification> notifications,
        CancellationToken cancellationToken)
    {
        foreach (var notification in notifications)
        {
            // Only what the bell needs to render - never ids of other
            // entities or anything the REST API wouldn't show this user.
            await _hub.Clients.User(notification.UserId.ToString()).SendAsync(
                NotificationHub.NotificationEvent,
                new
                {
                    id = notification.Id,
                    title = notification.Title,
                    message = notification.Message,
                    type = notification.Type,
                    createdAt = notification.CreatedAt,
                },
                cancellationToken);
        }
    }
}
