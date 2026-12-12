using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

/// <summary>
/// FG-7: SignalR'a bağlı kullanıcıları sayar. Aynı kullanıcı birden fazla cihazdan bağlanabileceği için
/// bağlantı sayısı tutulur; sayı sıfıra inince kullanıcı çevrimdışı sayılır.
/// </summary>
public sealed class UserPresenceTracker : IUserPresence
{
    private readonly ConcurrentDictionary<Guid, int> _connections = new();

    public void Connected(Guid userId) => _connections.AddOrUpdate(userId, 1, (_, n) => n + 1);

    public void Disconnected(Guid userId)
    {
        while (_connections.TryGetValue(userId, out var n))
        {
            if (n <= 1)
            {
                if (_connections.TryRemove(new KeyValuePair<Guid, int>(userId, n))) return;
            }
            else if (_connections.TryUpdate(userId, n - 1, n))
            {
                return;
            }
        }
    }

    public bool IsOnline(Guid userId) => _connections.ContainsKey(userId);
}

/// <summary>FG-7: Bellek içi telefon bildirimi kuyruğu (arka plan işleyicisi toplu gönderir).</summary>
public sealed class PushNotificationQueue : IPushNotificationQueue
{
    private readonly Channel<PushMessage> _channel = Channel.CreateBounded<PushMessage>(new BoundedChannelOptions(5000)
    {
        // Kuyruk dolarsa en eski bildirim düşer; istek akışı hiçbir zaman beklemez
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true
    });

    public ValueTask EnqueueAsync(PushMessage message, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(message, ct);

    public ValueTask<bool> WaitToReadAsync(CancellationToken ct) => _channel.Reader.WaitToReadAsync(ct);

    public bool TryRead([MaybeNullWhen(false)] out PushMessage message) => _channel.Reader.TryRead(out message);
}

/// <summary>
/// FG-7: Bildirim kaydedildikten sonra telefon bildirimine dönüştürür. Kurallar:
/// kullanıcı uygulamaya bağlıysa gönderilmez (SignalR ile zaten aldı), bildirim türü ayarlarda kapalıysa
/// gönderilmez, askıya alınmış / pasif kullanıcıya gönderilmez. Her kayıtlı cihaz için bir mesaj kuyruğa eklenir.
/// </summary>
public sealed class PushNotificationDispatcher : IPushNotificationDispatcher
{
    private readonly IUserRepository _users;
    private readonly IDeviceTokenRepository _devices;
    private readonly IUserPresence _presence;
    private readonly IPushNotificationQueue _queue;

    public PushNotificationDispatcher(
        IUserRepository users,
        IDeviceTokenRepository devices,
        IUserPresence presence,
        IPushNotificationQueue queue)
    {
        _users = users;
        _devices = devices;
        _presence = presence;
        _queue = queue;
    }

    public async Task DispatchAsync(IReadOnlyList<Notification> notifications, CancellationToken ct = default)
    {
        var offline = notifications.Where(n => !_presence.IsOnline(n.UserId)).ToList();
        if (offline.Count == 0) return;

        var userIds = offline.Select(n => n.UserId).Distinct().ToList();
        var preferences = await _users.Query()
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id) && u.IsActive && !u.IsSuspended)
            .Select(u => new PushPreferences(
                u.Id,
                u.NotifyFriendRequests,
                u.NotifyGroupShares,
                u.NotifyQuizReady,
                u.NotifyReportResults,
                u.NotifyReviewReminders))
            .ToDictionaryAsync(p => p.UserId, ct);

        if (preferences.Count == 0) return;

        var tokensByUser = (await _devices.GetByUsersAsync(preferences.Keys.ToList(), ct))
            .GroupBy(d => d.UserId)
            .ToDictionary(g => g.Key, g => g.Select(d => d.Token).ToList());

        foreach (var n in offline)
        {
            if (!preferences.TryGetValue(n.UserId, out var pref) || !pref.Allows(n.Type)) continue;
            if (!tokensByUser.TryGetValue(n.UserId, out var tokens)) continue;

            foreach (var token in tokens)
                await _queue.EnqueueAsync(new PushMessage(token, n.Title, n.Type, n.TargetId, n.Id), ct);
        }
    }

    private sealed record PushPreferences(
        Guid UserId,
        bool FriendRequests,
        bool GroupShares,
        bool QuizReady,
        bool ReportResults,
        bool ReviewReminders)
    {
        public bool Allows(NotificationType type) => type switch
        {
            NotificationType.FriendRequest or NotificationType.FriendAccepted => FriendRequests,
            NotificationType.GroupShare => GroupShares,
            NotificationType.QuizReady => QuizReady,
            NotificationType.ReportResult => ReportResults,
            NotificationType.ReviewReminder => ReviewReminders,
            _ => true
        };
    }
}

/// <summary>
/// FG-7: Expo Push Service ile telefon bildirimi gönderir (ücretsiz). Tek istekte en fazla 100 mesaj gider.
/// Servis bir anahtar için "DeviceNotRegistered" dönerse (uygulama silinmiş vb.) anahtar silinmek üzere bildirilir.
/// </summary>
public sealed class ExpoPushSender : IPushSender
{
    public const int MaxBatchSize = 100;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _http;
    private readonly ExpoPushOptions _options;
    private readonly ILogger<ExpoPushSender> _logger;

    public ExpoPushSender(HttpClient http, IOptions<ExpoPushOptions> options, ILogger<ExpoPushSender> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<PushSendResult> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken ct = default)
    {
        if (!_options.Enabled || messages.Count == 0)
            return new PushSendResult(0, 0, Array.Empty<string>());

        int sent = 0, failed = 0;
        var invalid = new List<string>();

        foreach (var batch in messages.Chunk(MaxBatchSize))
        {
            var payload = batch.Select(m => new
            {
                to = m.Token,
                title = m.Title,
                sound = "default",
                data = new { type = m.Type.ToString(), targetId = m.TargetId, notificationId = m.NotificationId }
            }).ToList();

            using var request = new HttpRequestMessage(HttpMethod.Post, _options.Endpoint)
            {
                Content = JsonContent.Create(payload, options: JsonOptions)
            };
            if (!string.IsNullOrWhiteSpace(_options.AccessToken))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.AccessToken);

            try
            {
                using var response = await _http.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Expo push isteği başarısız: {Status}", response.StatusCode);
                    failed += batch.Length;
                    continue;
                }

                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
                if (!doc.RootElement.TryGetProperty("data", out var tickets) || tickets.ValueKind != JsonValueKind.Array)
                {
                    failed += batch.Length;
                    continue;
                }

                // Yanıttaki biletler istek sırasıyla gelir
                int i = 0;
                foreach (var ticket in tickets.EnumerateArray())
                {
                    if (i >= batch.Length) break;
                    var status = ticket.TryGetProperty("status", out var st) ? st.GetString() : null;
                    if (status == "ok")
                    {
                        sent++;
                    }
                    else
                    {
                        failed++;
                        if (ticket.TryGetProperty("details", out var details) &&
                            details.ValueKind == JsonValueKind.Object &&
                            details.TryGetProperty("error", out var error) &&
                            error.GetString() == "DeviceNotRegistered")
                        {
                            invalid.Add(batch[i].Token);
                        }
                    }
                    i++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Expo push servisine ulaşılamadı.");
                failed += batch.Length;
            }
        }

        return new PushSendResult(sent, failed, invalid);
    }
}

/// <summary>FG-7: Cihaz kaydı. Bir telefon anahtarı tek kayıtta tutulur; hesap değişirse kayıt yeni kullanıcıya geçer.</summary>
public sealed class DeviceService : IDeviceService
{
    private static readonly Regex ExpoTokenRegex = new(@"^(ExponentPushToken|ExpoPushToken)\[[^\[\]\s]+\]$", RegexOptions.Compiled);
    private static readonly HashSet<string> Platforms = ["android", "ios"];

    private readonly IDeviceTokenRepository _devices;
    private readonly IUnitOfWork _uow;

    public DeviceService(IDeviceTokenRepository devices, IUnitOfWork uow)
    {
        _devices = devices;
        _uow = uow;
    }

    public async Task<DeviceDto> RegisterAsync(Guid userId, RegisterDeviceRequest request, CancellationToken ct = default)
    {
        var token = request.Token?.Trim() ?? string.Empty;
        var platform = request.Platform?.Trim().ToLowerInvariant() ?? string.Empty;

        if (token.Length == 0 || token.Length > 200 || !ExpoTokenRegex.IsMatch(token))
            throw new BusinessValidationException("Token", "Geçersiz bildirim anahtarı.");
        if (!Platforms.Contains(platform))
            throw new BusinessValidationException("Platform", "Platform \"android\" veya \"ios\" olmalıdır.");

        var device = await _devices.GetByTokenAsync(token, ct);
        if (device is null)
        {
            device = new DeviceToken { UserId = userId, Token = token, Platform = platform };
            await _devices.AddAsync(device, ct);
        }
        else
        {
            // Aynı telefonda başka hesapla giriş yapıldı: bildirimler artık yeni hesaba gider
            device.UserId = userId;
            device.Platform = platform;
        }

        await _uow.SaveChangesAsync(ct);
        return new DeviceDto(device.Id, device.Platform, device.CreatedAt);
    }

    public async Task RemoveAsync(Guid userId, Guid deviceId, CancellationToken ct = default)
    {
        var device = await _devices.GetByIdAsync(deviceId, ct);
        if (device is null || device.UserId != userId)
            throw new NotFoundException("Cihaz bulunamadı.");

        _devices.Remove(device);
        await _uow.SaveChangesAsync(ct);
    }
}

/// <summary>FG-7: Telefon bildirimi tercihleri (bildirim türü bazında aç / kapat).</summary>
public sealed class NotificationSettingsService : INotificationSettingsService
{
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _uow;

    public NotificationSettingsService(IUserRepository users, IUnitOfWork uow)
    {
        _users = users;
        _uow = uow;
    }

    public async Task<NotificationSettingsDto> GetAsync(Guid userId, CancellationToken ct = default) =>
        ToDto(await GetUserAsync(userId, ct));

    public async Task<NotificationSettingsDto> UpdateAsync(Guid userId, NotificationSettingsDto settings, CancellationToken ct = default)
    {
        var user = await GetUserAsync(userId, ct);
        user.NotifyFriendRequests = settings.FriendRequests;
        user.NotifyGroupShares = settings.GroupShares;
        user.NotifyQuizReady = settings.QuizReady;
        user.NotifyReportResults = settings.ReportResults;
        user.NotifyReviewReminders = settings.ReviewReminders;
        await _uow.SaveChangesAsync(ct);
        return ToDto(user);
    }

    private async Task<User> GetUserAsync(Guid userId, CancellationToken ct) =>
        await _users.GetByIdAsync(userId, ct) ?? throw new NotFoundException("Kullanıcı bulunamadı.");

    private static NotificationSettingsDto ToDto(User u) =>
        new(u.NotifyFriendRequests, u.NotifyGroupShares, u.NotifyQuizReady, u.NotifyReportResults, u.NotifyReviewReminders);
}
