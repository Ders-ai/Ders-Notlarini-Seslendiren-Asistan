using DersAsistani.Business.Abstract;
using DersAsistani.Business.Learning;
using DersAsistani.Core.DataAccess;
using DersAsistani.Core.Results;
using DersAsistani.DataAccess.Repositories.Abstract;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Learning;

namespace DersAsistani.Business.Concrete;

public class ReviewService(
    IFlashcardDeckRepository decks,
    IFlashcardReviewRepository reviews,
    IUnitOfWork unitOfWork,
    TimeProvider clock) : IReviewService
{
    public const int MaxSessionSize = 50;

    public async Task<ServiceResult<List<DueCardDto>>> GetDueCardsAsync(Guid userId, Guid? deckId, int limit, CancellationToken ct = default)
    {
        if (limit is < 1 or > MaxSessionSize)
            return ServiceResult<List<DueCardDto>>.Fail(ErrorType.Validation, $"limit 1 ile {MaxSessionSize} arasında olmalı.");

        if (deckId is { } id && !await decks.AnyAsync(d => d.Id == id && d.OwnerId == userId, ct))
            return ServiceResult<List<DueCardDto>>.Fail(ErrorType.NotFound, "Deste bulunamadı.");

        var now = clock.GetUtcNow().UtcDateTime;
        return ServiceResult<List<DueCardDto>>.Ok(await reviews.GetDueCardsAsync(userId, deckId, now, limit, ct));
    }

    public async Task<ServiceResult<ReviewResultDto>> SubmitAsync(Guid userId, Guid cardId, SubmitReviewRequest request, CancellationToken ct = default)
    {
        var card = await decks.GetCardWithDeckAsync(cardId, ct);
        // Başka kullanıcının kartı 403 değil 404 döner: kartın varlığı da sızdırılmaz.
        if (card is null || card.Deck.OwnerId != userId)
            return ServiceResult<ReviewResultDto>.Fail(ErrorType.NotFound, "Kart bulunamadı.");

        var now = clock.GetUtcNow().UtcDateTime;
        var state = await reviews.GetStateAsync(userId, cardId, ct);
        if (state is null)
        {
            state = new FlashcardReviewState { UserId = userId, FlashcardId = cardId, Box = LeitnerScheduler.MinBox };
            await reviews.AddAsync(state, ct);
        }

        var outcome = LeitnerScheduler.Review(state.Box, request.Correct, now);
        state.Box = outcome.NewBox;
        state.DueAt = outcome.NextDueAt;
        state.LastReviewedAt = now;
        state.ReviewCount++;
        if (request.Correct) state.CorrectCount++;
        if (outcome.Lapsed) state.LapseCount++;

        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult<ReviewResultDto>.Ok(
            new ReviewResultDto(cardId, outcome.PreviousBox, outcome.NewBox, outcome.NextDueAt, outcome.IntervalDays));
    }

    public async Task<ServiceResult<DeckReviewStatsDto>> GetDeckStatsAsync(Guid userId, Guid deckId, CancellationToken ct = default)
    {
        if (!await decks.AnyAsync(d => d.Id == deckId && d.OwnerId == userId, ct))
            return ServiceResult<DeckReviewStatsDto>.Fail(ErrorType.NotFound, "Deste bulunamadı.");

        var now = clock.GetUtcNow().UtcDateTime;
        return ServiceResult<DeckReviewStatsDto>.Ok(await reviews.GetDeckStatsAsync(userId, deckId, now, ct));
    }
}
