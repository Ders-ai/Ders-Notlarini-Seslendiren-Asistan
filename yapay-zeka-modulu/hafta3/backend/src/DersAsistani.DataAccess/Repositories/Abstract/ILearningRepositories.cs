using DersAsistani.Core.DataAccess;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Learning;

namespace DersAsistani.DataAccess.Repositories.Abstract;

public interface IFlashcardDeckRepository : IRepository<FlashcardDeck>
{
    Task<List<DeckDto>> ListByOwnerAsync(Guid ownerId, CancellationToken ct = default);
    Task<FlashcardDeck?> GetWithCardsAsync(Guid deckId, CancellationToken ct = default);
    Task<int> GetNextCardOrderAsync(Guid deckId, CancellationToken ct = default);
    Task AddCardAsync(Flashcard card, CancellationToken ct = default);
    /// <summary>Kartı destesiyle birlikte getirir (sahiplik kontrolü için).</summary>
    Task<Flashcard?> GetCardWithDeckAsync(Guid cardId, CancellationToken ct = default);
}

public interface IFlashcardReviewRepository : IRepository<FlashcardReviewState>
{
    Task<FlashcardReviewState?> GetStateAsync(Guid userId, Guid cardId, CancellationToken ct = default);

    /// <summary>
    /// Kullanıcının destelerinde tekrar zamanı gelmiş kartlar: önce zamanı en çok geçmiş olanlar,
    /// ardından hiç tekrar edilmemiş (yeni) kartlar deste içindeki sırasıyla.
    /// </summary>
    Task<List<DueCardDto>> GetDueCardsAsync(Guid userId, Guid? deckId, DateTime nowUtc, int limit, CancellationToken ct = default);

    Task<DeckReviewStatsDto> GetDeckStatsAsync(Guid userId, Guid deckId, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>Tekrar zamanı gelmiş en az bir kartı olan kullanıcılar (günlük hatırlatma için).</summary>
    Task<List<DueReminder>> GetDueRemindersAsync(DateTime nowUtc, CancellationToken ct = default);
}
