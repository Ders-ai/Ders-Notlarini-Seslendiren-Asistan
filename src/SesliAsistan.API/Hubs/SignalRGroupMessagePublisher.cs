using Microsoft.AspNetCore.SignalR;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.API.Hubs;

/// <summary>FG-7: Grup mesajını grubun bütün üyelerinin bağlı cihazlarına SignalR ile anlık iletir.</summary>
public class SignalRGroupMessagePublisher : IGroupMessagePublisher
{
    private readonly IHubContext<NotificationHub> _hub;

    public SignalRGroupMessagePublisher(IHubContext<NotificationHub> hub) => _hub = hub;

    public Task PublishAsync(IReadOnlyCollection<Guid> memberIds, GroupMessageDto message, CancellationToken ct = default) =>
        _hub.Clients.Groups(memberIds.Select(NotificationHub.UserGroup).ToList())
            .SendAsync(NotificationHub.GroupMessageEvent, message, ct);

    public Task PublishDeletedAsync(IReadOnlyCollection<Guid> memberIds, Guid groupId, Guid messageId, CancellationToken ct = default) =>
        _hub.Clients.Groups(memberIds.Select(NotificationHub.UserGroup).ToList())
            .SendAsync(NotificationHub.GroupMessageDeletedEvent, new { groupId, messageId }, ct);
}
