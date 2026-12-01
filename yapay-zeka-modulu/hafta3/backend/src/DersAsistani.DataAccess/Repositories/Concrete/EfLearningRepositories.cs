using DersAsistani.Core.DataAccess;
using DersAsistani.DataAccess.Context;
using DersAsistani.DataAccess.Repositories.Abstract;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Learning;
using Microsoft.EntityFrameworkCore;

namespace DersAsistani.DataAccess.Repositories.Concrete;

public class EfFlashcardDeckRepository(AppDbContext context)
    : EfRepositoryBase<FlashcardDeck, AppDbContext>(context), IFlashcardDeckRepository
{
    public Task<List<DeckDto>> ListByOwnerAsync(Guid ownerId, CancellationToken ct = default) =>
        // Kart sayısı ayrı sorgularla değil tek projeksiyon sorgusuyla alınır (N+1 olmasın).
        Set.Where(d => d.OwnerId == ownerId)
           .OrderByDescending(d => d.CreatedAt)
           .Select(d => new DeckDto(d.Id, d.Title, d.DocumentId, d.Visibility, d.Cards.Count, d.CreatedAt))
           .ToListAsync(ct);

    public Task<FlashcardDeck?> GetWithCardsAsync(Guid deckId, CancellationToken ct = default) =>
        Set.Include(d => d.Cards.OrderBy(c => c.Order))
           .AsNoTracking()
           .FirstOrDefaultAsync(d => d.Id == deckId, ct);

    public async Task<int> GetNextCardOrderAsync(Guid deckId, CancellationToken ct = default) =>
        (await Context.Flashcards.Where(c => c.DeckId == deckId).MaxAsync(c => (int?)c.Order, ct) ?? 0) + 1;

    public async Task AddCardAsync(Flashcard card, CancellationToken ct = default) =>
        await Context.Flashcards.AddAsync(card, ct);

    public Task<Flashcard?> GetCardWithDeckAsync(Guid cardId, CancellationToken ct = default) =>
        Context.Flashcards.Include(c => c.Deck)
           .AsNoTracking()
           .FirstOrDefaultAsync(c => c.Id == cardId, ct);
}

public class EfFlashcardReviewRepository(AppDbContext context)
    : EfRepositoryBase<FlashcardReviewState, AppDbContext>(context), IFlashcardReviewRepository
{
    public Task<FlashcardReviewState?> GetStateAsync(Guid userId, Guid cardId, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(s => s.UserId == userId && s.FlashcardId == cardId, ct);

    public Task<List<DueCardDto>> GetDueCardsAsync(Guid userId, Guid? deckId, DateTime nowUtc, int limit, CancellationToken ct = default)
    {
        var cards = Context.Flashcards.Where(c => c.Deck.OwnerId == userId);
        if (deckId is not null)
            cards = cards.Where(c => c.DeckId == deckId);

        // Kartlar, kullanıcının ilerleme kayıtlarıyla LEFT JOIN edilir; kaydı olmayan kart "yeni"dir.
        var query =
            from c in cards
            join s in Set.Where(s => s.UserId == userId) on c.Id equals s.FlashcardId into states
            from s in states.DefaultIfEmpty()
            where s == null || s.DueAt <= nowUtc
            orderby s == null ? 1 : 0, s == null ? (DateTime?)null : s.DueAt, c.Deck.CreatedAt, c.Order
            select new DueCardDto(
                c.Id, c.DeckId, c.Deck.Title, c.Front, c.Back,
                s == null ? 1 : s.Box,
                s == null ? (DateTime?)null : s.DueAt,
                s == null);

        return query.Take(limit).ToListAsync(ct);
    }

    public async Task<DeckReviewStatsDto> GetDeckStatsAsync(Guid userId, Guid deckId, DateTime nowUtc, CancellationToken ct = default)
    {
        var totalCards = await Context.Flashcards.CountAsync(c => c.DeckId == deckId, ct);

        var states = Set.Where(s => s.UserId == userId && s.Flashcard.DeckId == deckId);
        var perBox = await states.GroupBy(s => s.Box)
            .Select(g => new { Box = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var dueReviewed = await states.CountAsync(s => s.DueAt <= nowUtc, ct);
        var nextDue = await states.Where(s => s.DueAt > nowUtc).MinAsync(s => (DateTime?)s.DueAt, ct);

        var boxCounts = new int[5];
        foreach (var row in perBox)
            boxCounts[row.Box - 1] = row.Count;

        var reviewed = boxCounts.Sum();
        var newCards = totalCards - reviewed;
        var mastered = totalCards == 0 ? 0 : Math.Round(100.0 * boxCounts[4] / totalCards, 1);

        return new DeckReviewStatsDto(deckId, totalCards, newCards, dueReviewed + newCards, boxCounts, mastered, nextDue);
    }

    public Task<List<DueReminder>> GetDueRemindersAsync(DateTime nowUtc, CancellationToken ct = default) =>
        Set.Where(s => s.DueAt <= nowUtc)
           .GroupBy(s => s.UserId)
           .Select(g => new DueReminder(g.Key, g.Count()))
           .ToListAsync(ct);
}
