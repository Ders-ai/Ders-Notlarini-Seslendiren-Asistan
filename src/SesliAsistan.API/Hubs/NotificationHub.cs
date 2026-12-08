using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SesliAsistan.API.Extensions;

namespace SesliAsistan.API.Hubs;

/// <summary>FG-7: Anlık bildirimler için SignalR Hub (/hubs/notifications).</summary>
[Authorize(Policy = "StudentOrAdmin")]
public class NotificationHub : Hub
{
    /// <summary>İstemcinin dinlemesi gereken olay adı: connection.on("notification", ...).</summary>
    public const string NotificationEvent = "notification";

    /// <summary>Kullanıcıya özel SignalR grubu (aynı kullanıcının tüm cihazları).</summary>
    public static string UserGroup(Guid userId) => $"user_{userId}";

    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.GetUserId();
        if (userId.HasValue)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId.Value));
        }
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.User?.GetUserId();
        if (userId.HasValue)
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, UserGroup(userId.Value));
        }
        await base.OnDisconnectedAsync(exception);
    }
}
