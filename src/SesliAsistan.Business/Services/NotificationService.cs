using Microsoft.Extensions.Logging;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

public class NotificationService : INotificationService
{
    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<NotificationService> _logger;
    private readonly INotificationPublisher _publisher;
    private readonly IPushNotificationDispatcher? _push;

    public NotificationService(
        INotificationRepository notifications,
        IUnitOfWork uow,
        ILogger<NotificationService> logger,
        INotificationPublisher? publisher = null,
        IPushNotificationDispatcher? push = null)
    {
        _notifications = notifications;
        _uow = uow;
        _logger = logger;
        _publisher = publisher ?? NullNotificationPublisher.Instance;
        _push = push;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(Guid userId, CancellationToken ct = default)
    {
        var list = await _notifications.GetByUserAsync(userId, 50, ct);
        return list.Select(ToDto).ToList();
    }

    public async Task MarkAsReadAsync(Guid userId, CancellationToken ct = default)
    {
        await _notifications.MarkAllAsReadAsync(userId, ct);
        await _uow.SaveChangesAsync(ct);
    }

    public Task SendNotificationAsync(Guid userId, string title, string message, CancellationToken ct = default) =>
        SendNotificationsAsync([userId], NotificationType.General, title, message, null, ct);

    public Task SendNotificationAsync(
        Guid userId, NotificationType type, string title, string message, Guid? targetId = null, CancellationToken ct = default) =>
        SendNotificationsAsync([userId], type, title, message, targetId, ct);

    public Task SendNotificationsAsync(IEnumerable<Guid> userIds, string title, string message, CancellationToken ct = default) =>
        SendNotificationsAsync(userIds, NotificationType.General, title, message, null, ct);

    public async Task SendNotificationsAsync(
        IEnumerable<Guid> userIds, NotificationType type, string title, string message, Guid? targetId = null, CancellationToken ct = default)
    {
        var created = new List<Notification>();
        foreach (var userId in userIds.Distinct())
        {
            var notification = new Notification
            {
                UserId = userId,
                Title = title,
                Message = message,
                IsRead = false,
                Type = type,
                TargetId = targetId
            };
            await _notifications.AddAsync(notification, ct);
            created.Add(notification);
        }

        if (created.Count == 0) return;

        // Önce kalıcı kayıt: bağlantı yoksa istemci bildirimi REST uç noktasından alır
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("{Count} kullanıcı için bildirim kaydedildi: {Title}", created.Count, title);

        // Sonra anlık iletim (SignalR). İletim hatası kaydı geri almaz.
        foreach (var notification in created)
        {
            try
            {
                await _publisher.PublishAsync(notification.UserId, ToDto(notification), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Bildirim anlık iletilemedi: Kullanıcı {UserId}", notification.UserId);
            }
        }

        // Uygulamaya bağlı olmayan kullanıcılara telefon bildirimi (ayarı açıksa); hata kaydı etkilemez
        if (_push is not null)
        {
            try
            {
                await _push.DispatchAsync(created, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Telefon bildirimi kuyruğa eklenemedi: {Title}", title);
            }
        }
    }

    private static NotificationDto ToDto(Notification n) =>
        new(n.Id, n.Title, n.Message, n.IsRead, n.CreatedAt, n.Type, n.TargetId);
}

/// <summary>Anlık iletim yapılandırılmadığında (ör. birim testleri) kullanılan boş uygulama.</summary>
public sealed class NullNotificationPublisher : INotificationPublisher
{
    public static readonly NullNotificationPublisher Instance = new();

    public Task PublishAsync(Guid userId, NotificationDto notification, CancellationToken ct = default) =>
        Task.CompletedTask;
}
