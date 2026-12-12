using Microsoft.Extensions.Options;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Learning;
using SesliAsistan.Business.Options;

namespace SesliAsistan.API.BackgroundJobs;

/// <summary>
/// Hafta 8: Her gün ayarlanan saatte (varsayılan 16:00 UTC = 19:00 Türkiye) tekrar zamanı gelmiş kartı olan
/// kullanıcılara hatırlatma gönderir. Bir sonraki çalışma zamanı, o günün saati geçtiyse ertesi güne kaydırılır.
/// </summary>
public class ReviewReminderWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<ReviewReminderOptions> _options;
    private readonly TimeProvider _clock;
    private readonly ILogger<ReviewReminderWorker> _logger;

    public ReviewReminderWorker(
        IServiceScopeFactory scopeFactory,
        IOptions<ReviewReminderOptions> options,
        TimeProvider clock,
        ILogger<ReviewReminderWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options;
        _clock = clock;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Value.Enabled)
        {
            _logger.LogInformation("Aralıklı tekrar hatırlatması kapalı (ReviewReminder:Enabled = false).");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = LeitnerScheduler.DelayUntilNextRun(_clock.GetUtcNow().UtcDateTime, _options.Value.HourUtc);
            await Task.Delay(delay, _clock, stoppingToken);
            await RunOnceAsync(stoppingToken);
        }
    }

    /// <summary>Hatırlatmaları bir kez gönderir. Bir günün hatası görevi durdurmaz; ertesi gün yeniden denenir.</summary>
    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var sent = await scope.ServiceProvider.GetRequiredService<IReviewReminderService>().SendDueRemindersAsync(ct);
            _logger.LogInformation("Aralıklı tekrar hatırlatması {Count} kullanıcıya gönderildi.", sent);
            return sent;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Aralıklı tekrar hatırlatmaları gönderilemedi.");
            return 0;
        }
    }
}
