using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SesliAsistan.API.Extensions;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.API.Hubs;

/// <summary>FG-7: Anlık bildirimler için SignalR Hub (/hubs/notifications).</summary>
[Authorize(Policy = "StudentOrAdmin")]
public class NotificationHub : Hub
{
    /// <summary>İstemcinin dinlemesi gereken olay adı: connection.on("notification", ...).</summary>
    public const string NotificationEvent = "notification";

    /// <summary>Grup sohbetine yeni mesaj: connection.on("groupMessage", ...). Gövde: GroupMessageDto.</summary>
    public const string GroupMessageEvent = "groupMessage";

    /// <summary>Grup sohbetinden mesaj silindi: connection.on("groupMessageDeleted", ...). Gövde: { groupId, messageId }.</summary>
    public const string GroupMessageDeletedEvent = "groupMessageDeleted";

    /// <summary>Kullanıcıya özel SignalR grubu (aynı kullanıcının tüm cihazları).</summary>
    public static string UserGroup(Guid userId) => $"user_{userId}";

    private readonly IUserPresence _presence;

    public NotificationHub(IUserPresence presence) => _presence = presence;

    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.GetUserId();
        if (userId.HasValue)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId.Value));
            // Bağlı kullanıcıya telefon bildirimi gönderilmez (bildirimi SignalR ile anında alır)
            _presence.Connected(userId.Value);
        }
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.User?.GetUserId();
        if (userId.HasValue)
        {
            _presence.Disconnected(userId.Value);
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, UserGroup(userId.Value));
        }
        await base.OnDisconnectedAsync(exception);
    }
}
