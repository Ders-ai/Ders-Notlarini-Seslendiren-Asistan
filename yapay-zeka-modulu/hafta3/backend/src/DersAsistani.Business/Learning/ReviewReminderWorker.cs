using DersAsistani.Business.Abstract;
using DersAsistani.Business.Options;
using DersAsistani.DataAccess.Repositories.Abstract;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DersAsistani.Business.Learning;

/// <summary>
/// Her gün ayarlanan saatte (varsayılan 16:00 UTC = 19:00 Türkiye) tekrar günü gelmiş kartı olan
/// kullanıcılara hatırlatma gönderir. Gönderim IReviewReminderSender üzerinden yapılır.
/// </summary>
public class ReviewReminderWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<ReviewReminderOptions> options,
    TimeProvider clock,
    ILogger<ReviewReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            await Task.Delay(DelayUntilNextRun(now, options.Value.HourUtc), clock, stoppingToken);
            try
            {
                var sent = await SendDueRemindersAsync(stoppingToken);
                logger.LogInformation("Aralıklı tekrar hatırlatması {Count} kullanıcıya gönderildi.", sent);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Bir günün hatası servisi durdurmasın; ertesi gün yeniden denenir.
                logger.LogError(ex, "Aralıklı tekrar hatırlatmaları gönderilemedi.");
            }
        }
    }

    public async Task<int> SendDueRemindersAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var reviews = scope.ServiceProvider.GetRequiredService<IFlashcardReviewRepository>();
        var sender = scope.ServiceProvider.GetRequiredService<IReviewReminderSender>();

        var reminders = await reviews.GetDueRemindersAsync(clock.GetUtcNow().UtcDateTime, ct);
        foreach (var reminder in reminders)
            await sender.SendAsync(reminder, ct);
        return reminders.Count;
    }

    /// <summary>Bir sonraki çalışma saatine kalan süre (bugünün saati geçtiyse yarın).</summary>
    public static TimeSpan DelayUntilNextRun(DateTime nowUtc, int hourUtc)
    {
        var next = nowUtc.Date.AddHours(Math.Clamp(hourUtc, 0, 23));
        if (next <= nowUtc) next = next.AddDays(1);
        return next - nowUtc;
    }
}

/// <summary>Varsayılan gönderici: yalnızca loglar. Telefon bildirimi servisi bunun yerine kaydedilir.</summary>
public class LoggingReviewReminderSender(ILogger<LoggingReviewReminderSender> logger) : IReviewReminderSender
{
    public Task SendAsync(Entities.Dtos.DueReminder reminder, CancellationToken ct = default)
    {
        logger.LogInformation("Kullanıcı {UserId}: tekrar edilecek {Count} kart var.", reminder.UserId, reminder.DueCount);
        return Task.CompletedTask;
    }
}
