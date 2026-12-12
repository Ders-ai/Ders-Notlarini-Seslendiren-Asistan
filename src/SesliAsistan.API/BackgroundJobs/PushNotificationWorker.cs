using SesliAsistan.Business.Interfaces;
using SesliAsistan.DataAccess.Repositories;

namespace SesliAsistan.API.BackgroundJobs;

/// <summary>
/// FG-7: Kuyruktaki telefon bildirimlerini toplu (en fazla 100'lük gruplar) gönderir; istek akışı beklemez.
/// Expo "DeviceNotRegistered" dediği anahtarları (uygulama silinmiş, anahtar yenilenmiş) veritabanından siler.
/// </summary>
public class PushNotificationWorker : BackgroundService
{
    private const int BatchSize = 100;

    private readonly IPushNotificationQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<PushNotificationWorker> _logger;

    public PushNotificationWorker(
        IPushNotificationQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<PushNotificationWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Telefon bildirimi servisi başladı.");

        try
        {
            while (await _queue.WaitToReadAsync(stoppingToken))
            {
                var batch = new List<PushMessage>(BatchSize);
                while (batch.Count < BatchSize && _queue.TryRead(out var message))
                    batch.Add(message);

                if (batch.Count == 0) continue;

                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var sender = scope.ServiceProvider.GetRequiredService<IPushSender>();
                    var result = await sender.SendAsync(batch, stoppingToken);

                    if (result.InvalidTokens.Count > 0)
                    {
                        var devices = scope.ServiceProvider.GetRequiredService<IDeviceTokenRepository>();
                        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                        var removed = await devices.RemoveByTokensAsync(result.InvalidTokens, stoppingToken);
                        await uow.SaveChangesAsync(stoppingToken);
                        _logger.LogInformation("Geçersiz {Count} cihaz anahtarı silindi.", removed);
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogError(ex, "Telefon bildirimi gönderiminde hata.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Uygulama kapanıyor
        }
    }
}
