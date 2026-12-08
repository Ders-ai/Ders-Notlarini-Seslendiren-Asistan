using Microsoft.AspNetCore.SignalR;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.API.Hubs;

/// <summary>FG-7: Kaydedilen bildirimi kullanıcının bağlı tüm cihazlarına SignalR ile anlık iletir.</summary>
public class SignalRNotificationPublisher : INotificationPublisher
{
    private readonly IHubContext<NotificationHub> _hub;

    public SignalRNotificationPublisher(IHubContext<NotificationHub> hub) => _hub = hub;

    public Task PublishAsync(Guid userId, NotificationDto notification, CancellationToken ct = default) =>
        _hub.Clients.Group(NotificationHub.UserGroup(userId))
            .SendAsync(NotificationHub.NotificationEvent, notification, ct);
}
