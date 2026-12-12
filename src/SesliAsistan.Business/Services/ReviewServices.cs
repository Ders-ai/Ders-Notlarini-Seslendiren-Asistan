using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Learning;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

/// <summary>
/// Hafta 8: Leitner kutu sistemiyle aralıklı tekrar. İlerleme kullanıcı ve kart başına flashcard_review_states
/// tablosunda tutulur; kaydı olmayan kart "yeni"dir ve kayıt yalnızca ilk cevapta açılır.
/// </summary>
public class ReviewService : IReviewService
{
    public const int DefaultSessionSize = 20;
    public const int MaxSessionSize = 50;

    private readonly IFlashcardDeckRepository _decks;
    private readonly IGenericRepository<Flashcard> _cards;
    private readonly IFlashcardReviewRepository _reviews;
    private readonly IUnitOfWork _uow;
    private readonly TimeProvider _clock;

    public ReviewService(
        IFlashcardDeckRepository decks,
        IGenericRepository<Flashcard> cards,
        IFlashcardReviewRepository reviews,
        IUnitOfWork uow,
        TimeProvider clock)
    {
        _decks = decks;
        _cards = cards;
        _reviews = reviews;
        _uow = uow;
        _clock = clock;
    }

    public async Task<IReadOnlyList<DueCardDto>> GetDueCardsAsync(Guid userId, Guid? deckId, int limit, CancellationToken ct = default)
    {
        if (limit is < 1 or > MaxSessionSize)
            throw new BusinessValidationException("limit", $"limit 1 ile {MaxSessionSize} arasında olmalıdır.");

        if (deckId is { } id)
            await EnsureDeckOwnerAsync(userId, id, ct);

        var rows = await _reviews.GetDueCardsAsync(userId, deckId, Now, limit, ct);
        return rows.Select(r => new DueCardDto(r.CardId, r.DeckId, r.DeckTitle, r.Front, r.Back, r.Box, r.DueAt, r.IsNew)).ToList();
    }

    public async Task<ReviewResultDto> SubmitAsync(Guid userId, Guid cardId, SubmitReviewRequest request, CancellationToken ct = default)
    {
        var card = await _cards.Query().AsNoTracking().Include(c => c.Deck).FirstOrDefaultAsync(c => c.Id == cardId, ct);
        // Başka kullanıcının kartı 403 değil 404 döner: kartın varlığı da sızdırılmaz.
        if (card is null || card.Deck.OwnerId != userId)
            throw new NotFoundException("Kart bulunamadı.");

        var now = Now;
        var state = await _reviews.GetStateAsync(userId, cardId, ct);
        if (state is null)
        {
            state = new FlashcardReviewState { UserId = userId, FlashcardId = cardId, Box = LeitnerScheduler.MinBox };
            await _reviews.AddAsync(state, ct);
        }

        var outcome = LeitnerScheduler.Review(state.Box, request.Correct, now);
        state.Box = outcome.NewBox;
        state.DueAt = outcome.NextDueAt;
        state.LastReviewedAt = now;
        state.ReviewCount++;
        if (request.Correct) state.CorrectCount++;
        if (outcome.Lapsed) state.LapseCount++;

        await _uow.SaveChangesAsync(ct);
        return new ReviewResultDto(cardId, outcome.PreviousBox, outcome.NewBox, outcome.NextDueAt, outcome.IntervalDays);
    }

    public async Task<DeckReviewStatsDto> GetDeckStatsAsync(Guid userId, Guid deckId, CancellationToken ct = default)
    {
        await EnsureDeckOwnerAsync(userId, deckId, ct);

        var s = await _reviews.GetDeckStatsAsync(userId, deckId, Now, ct);
        var mastered = s.TotalCards == 0 ? 0 : Math.Round(100.0 * s.BoxCounts[LeitnerScheduler.MaxBox - 1] / s.TotalCards, 1);
        return new DeckReviewStatsDto(deckId, s.TotalCards, s.NewCards, s.DueNow, s.BoxCounts, mastered, s.NextDueAt);
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private async Task EnsureDeckOwnerAsync(Guid userId, Guid deckId, CancellationToken ct)
    {
        if (!await _decks.Query().AnyAsync(d => d.Id == deckId && d.OwnerId == userId, ct))
            throw new NotFoundException("Deste bulunamadı.");
    }
}

/// <summary>
/// Hafta 8: Tekrar zamanı gelmiş kartı olan kullanıcılara günlük hatırlatma. Bildirim ayarında tekrar
/// hatırlatmasını kapatan, pasif ya da askıdaki kullanıcılara ve o gün zaten hatırlatma alanlara gönderilmez
/// (sunucu aynı gün yeniden başlatılsa bile ikinci hatırlatma gitmez).
/// </summary>
public class ReviewReminderService : IReviewReminderService
{
    private readonly IFlashcardReviewRepository _reviews;
    private readonly IUserRepository _users;
    private readonly IGenericRepository<Notification> _notifications;
    private readonly IReviewReminderSender _sender;
    private readonly TimeProvider _clock;
    private readonly ILogger<ReviewReminderService> _logger;

    public ReviewReminderService(
        IFlashcardReviewRepository reviews,
        IUserRepository users,
        IGenericRepository<Notification> notifications,
        IReviewReminderSender sender,
        TimeProvider clock,
        ILogger<ReviewReminderService> logger)
    {
        _reviews = reviews;
        _users = users;
        _notifications = notifications;
        _sender = sender;
        _clock = clock;
        _logger = logger;
    }

    public async Task<int> SendDueRemindersAsync(CancellationToken ct = default)
    {
        var now = _clock.GetUtcNow().UtcDateTime;
        var due = await _reviews.GetDueRemindersAsync(now, ct);
        if (due.Count == 0) return 0;

        var ids = due.Select(d => d.UserId).ToList();
        var eligible = (await _users.Query().AsNoTracking()
                .Where(u => ids.Contains(u.Id) && u.IsActive && !u.IsDeleted && !u.IsSuspended && u.NotifyReviewReminders)
                .Select(u => u.Id)
                .ToListAsync(ct))
            .ToHashSet();

        var startOfDay = now.Date;
        var alreadyReminded = (await _notifications.Query().AsNoTracking()
                .Where(n => n.Type == NotificationType.ReviewReminder && n.CreatedAt >= startOfDay && ids.Contains(n.UserId))
                .Select(n => n.UserId)
                .Distinct()
                .ToListAsync(ct))
            .ToHashSet();

        var sent = 0;
        foreach (var row in due.Where(d => eligible.Contains(d.UserId) && !alreadyReminded.Contains(d.UserId)))
        {
            try
            {
                await _sender.SendAsync(new DueReminder(row.UserId, row.DueCount), ct);
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Bir kullanıcıdaki hata diğerlerinin hatırlatmasını engellemez
                _logger.LogWarning(ex, "Kullanıcı {UserId} için tekrar hatırlatması gönderilemedi.", row.UserId);
            }
        }
        return sent;
    }
}

/// <summary>Hatırlatmayı "Tekrar hatırlatması" türünde bildirim olarak gönderir; kullanıcı çevrimdışıysa telefona da gider.</summary>
public class NotificationReviewReminderSender : IReviewReminderSender
{
    private readonly INotificationService _notifications;

    public NotificationReviewReminderSender(INotificationService notifications) => _notifications = notifications;

    public Task SendAsync(DueReminder reminder, CancellationToken ct = default) =>
        _notifications.SendNotificationAsync(
            reminder.UserId,
            NotificationType.ReviewReminder,
            "Tekrar zamanı",
            $"Bugün tekrar edilecek {reminder.DueCount} bilgi kartın var.",
            null,
            ct);
}
