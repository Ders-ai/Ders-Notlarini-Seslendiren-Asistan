using Microsoft.EntityFrameworkCore;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.Entities.Common;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.DataAccess.Repositories;

public interface IGenericRepository<T> where T : BaseEntity
{
    Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default);
    IQueryable<T> Query();
    Task AddAsync(T entity, CancellationToken ct = default);
    void Update(T entity);
    void Remove(T entity);
}

public class GenericRepository<T> : IGenericRepository<T> where T : BaseEntity
{
    protected readonly AppDbContext Context;
    protected readonly DbSet<T> Set;

    public GenericRepository(AppDbContext context)
    {
        Context = context;
        Set = context.Set<T>();
    }

    public Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(x => x.Id == id, ct);

    public IQueryable<T> Query() => Set.AsQueryable();

    public async Task AddAsync(T entity, CancellationToken ct = default) => await Set.AddAsync(entity, ct);

    public void Update(T entity) => Set.Update(entity);

    public void Remove(T entity) => Set.Remove(entity);
}

public interface IUserRepository : IGenericRepository<User>
{
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string email, CancellationToken ct = default);
}

public class UserRepository : GenericRepository<User>, IUserRepository
{
    public UserRepository(AppDbContext context) : base(context) { }

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(u => u.Email == email, ct);

    public Task<bool> EmailExistsAsync(string email, CancellationToken ct = default) =>
        Set.IgnoreQueryFilters().AnyAsync(u => u.Email == email, ct);
}

public interface IRefreshTokenRepository : IGenericRepository<RefreshToken>
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);
}

public class RefreshTokenRepository : GenericRepository<RefreshToken>, IRefreshTokenRepository
{
    public RefreshTokenRepository(AppDbContext context) : base(context) { }

    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        Set.Include(t => t.User).FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);
}

public interface IDocumentRepository : IGenericRepository<Document>
{
    Task<(IReadOnlyList<Document> Items, int Total)> GetPagedByOwnerAsync(
        Guid ownerId, int page, int pageSize, string? search, CancellationToken ct = default);
    Task<Document?> GetWithSectionsAsync(Guid id, CancellationToken ct = default);
}

public class DocumentRepository : GenericRepository<Document>, IDocumentRepository
{
    public DocumentRepository(AppDbContext context) : base(context) { }

    public async Task<(IReadOnlyList<Document> Items, int Total)> GetPagedByOwnerAsync(
        Guid ownerId, int page, int pageSize, string? search, CancellationToken ct = default)
    {
        var query = Set.AsNoTracking().Where(d => d.OwnerId == ownerId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(d => d.Title.ToLower().Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(d => d.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public Task<Document?> GetWithSectionsAsync(Guid id, CancellationToken ct = default) =>
        Set.AsNoTracking()
           .Include(d => d.Sections.OrderBy(s => s.OrderIndex))
           .FirstOrDefaultAsync(d => d.Id == id, ct);
}

public interface IPasswordResetCodeRepository : IGenericRepository<PasswordResetCode>
{
    Task<PasswordResetCode?> GetLatestValidCodeAsync(Guid userId, CancellationToken ct = default);
    Task InvalidateUserCodesAsync(Guid userId, CancellationToken ct = default);
}

public class PasswordResetCodeRepository : GenericRepository<PasswordResetCode>, IPasswordResetCodeRepository
{
    public PasswordResetCodeRepository(AppDbContext context) : base(context) { }

    public Task<PasswordResetCode?> GetLatestValidCodeAsync(Guid userId, CancellationToken ct = default) =>
        Set.Where(c => c.UserId == userId && !c.IsUsed && c.FailedAttempts < 5 && c.ExpiresAt > DateTime.UtcNow)
           .OrderByDescending(c => c.CreatedAt)
           .FirstOrDefaultAsync(ct);

    public async Task InvalidateUserCodesAsync(Guid userId, CancellationToken ct = default)
    {
        var activeCodes = await Set.Where(c => c.UserId == userId && !c.IsUsed).ToListAsync(ct);
        foreach (var code in activeCodes)
        {
            code.IsUsed = true;
        }
    }
}

public interface IAudioAssetRepository : IGenericRepository<AudioAsset>
{
    Task<AudioAsset?> FindByHashAsync(string contentHash, string voice, decimal speed, CancellationToken ct = default);
}

public class AudioAssetRepository : GenericRepository<AudioAsset>, IAudioAssetRepository
{
    public AudioAssetRepository(AppDbContext context) : base(context) { }

    public Task<AudioAsset?> FindByHashAsync(string contentHash, string voice, decimal speed, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(a => a.ContentHash == contentHash && a.Voice == voice && a.Speed == speed, ct);
}

public interface IListeningProgressRepository : IGenericRepository<ListeningProgress>
{
    Task<ListeningProgress?> GetByDocumentAsync(Guid userId, Guid documentId, CancellationToken ct = default);
}

public class ListeningProgressRepository : GenericRepository<ListeningProgress>, IListeningProgressRepository
{
    public ListeningProgressRepository(AppDbContext context) : base(context) { }

    public Task<ListeningProgress?> GetByDocumentAsync(Guid userId, Guid documentId, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(p => p.UserId == userId && p.DocumentId == documentId, ct);
}

public interface ISummaryRepository : IGenericRepository<Summary>
{
    /// <summary>Aynı kullanıcının aynı belgede aynı uzunlukta ürettiği, metni birebir aynı özeti bulur.</summary>
    Task<Summary?> FindSameAsync(Guid ownerId, Guid documentId, SummaryLength length, string content, CancellationToken ct = default);

    /// <summary>
    /// Aynı kullanıcının aynı bölümden aynı uzunlukta, bölüm metni değişmeden (<paramref name="sourceHash"/>) ürettiği
    /// yapay zekâ özetini bulur. Üretilen metin her seferinde farklı olabileceği için metne göre aranmaz.
    /// </summary>
    Task<Summary?> FindGeneratedAsync(Guid ownerId, Guid documentId, Guid sectionId, SummaryLength length, string sourceHash, CancellationToken ct = default);
}

public class SummaryRepository : GenericRepository<Summary>, ISummaryRepository
{
    public SummaryRepository(AppDbContext context) : base(context) { }

    public Task<Summary?> FindSameAsync(Guid ownerId, Guid documentId, SummaryLength length, string content, CancellationToken ct = default) =>
        Set.Where(s => s.OwnerId == ownerId && s.DocumentId == documentId && s.Length == length && s.Content == content)
           .OrderBy(s => s.CreatedAt)
           .FirstOrDefaultAsync(ct);

    public Task<Summary?> FindGeneratedAsync(Guid ownerId, Guid documentId, Guid sectionId, SummaryLength length, string sourceHash, CancellationToken ct = default) =>
        Set.Where(s => s.OwnerId == ownerId && s.DocumentId == documentId && s.SectionId == sectionId &&
                       s.Length == length && s.SourceHash == sourceHash)
           .OrderBy(s => s.CreatedAt)
           .FirstOrDefaultAsync(ct);
}

// ---- FG-6: Bilgi Kartı ve Test Repositories ----

public interface IFlashcardDeckRepository : IGenericRepository<FlashcardDeck>
{
    Task<FlashcardDeck?> GetWithCardsAsync(Guid deckId, CancellationToken ct = default);
    Task<IReadOnlyList<FlashcardDeck>> GetByOwnerAsync(Guid ownerId, CancellationToken ct = default);

    /// <summary>Deste listesi: kart sayısı veritabanında sayılır, kartlar yüklenmez (tek sorgu).</summary>
    Task<IReadOnlyList<DeckSummaryRow>> GetSummariesByOwnerAsync(Guid ownerId, CancellationToken ct = default);
}

public record DeckSummaryRow(Guid Id, Guid DocumentId, string Title, int CardCount, PrivacyLevel Privacy, DateTime CreatedAt);

public class FlashcardDeckRepository : GenericRepository<FlashcardDeck>, IFlashcardDeckRepository
{
    public FlashcardDeckRepository(AppDbContext context) : base(context) { }

    public Task<FlashcardDeck?> GetWithCardsAsync(Guid deckId, CancellationToken ct = default) =>
        Set.Include(d => d.Cards.OrderBy(c => c.OrderIndex))
           .FirstOrDefaultAsync(d => d.Id == deckId, ct);

    public async Task<IReadOnlyList<FlashcardDeck>> GetByOwnerAsync(Guid ownerId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
                 .Where(d => d.OwnerId == ownerId)
                 .Include(d => d.Cards)
                 .OrderByDescending(d => d.CreatedAt)
                 .ToListAsync(ct);

    public async Task<IReadOnlyList<DeckSummaryRow>> GetSummariesByOwnerAsync(Guid ownerId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
                 .Where(d => d.OwnerId == ownerId)
                 .OrderByDescending(d => d.CreatedAt)
                 .Select(d => new DeckSummaryRow(d.Id, d.DocumentId, d.Title, d.Cards.Count, d.Privacy, d.CreatedAt))
                 .ToListAsync(ct);
}

public interface IQuizRepository : IGenericRepository<Quiz>
{
    Task<Quiz?> GetWithQuestionsAsync(Guid quizId, CancellationToken ct = default);
    /// <summary>Puanlama gibi salt okunur işlemler için: değişiklik izlenmez.</summary>
    Task<Quiz?> GetWithQuestionsReadOnlyAsync(Guid quizId, CancellationToken ct = default);
    Task<IReadOnlyList<QuizListRow>> GetListByOwnerAsync(Guid ownerId, CancellationToken ct = default);
    Task<IReadOnlyList<Quiz>> GetByOwnerAsync(Guid ownerId, CancellationToken ct = default);
    Task<int> GetDailyCountAsync(Guid userId, DateTime dateUtc, CancellationToken ct = default);
}

public record QuizListRow(Guid Id, Guid DocumentId, string Title, string DocumentTitle, int QuestionCount,
    QuizStatus Status, int? LastScore, int Attempts, DateTime CreatedAt);

public class QuizRepository : GenericRepository<Quiz>, IQuizRepository
{
    public QuizRepository(AppDbContext context) : base(context) { }

    public Task<Quiz?> GetWithQuestionsAsync(Guid quizId, CancellationToken ct = default) =>
        Set.Include(q => q.Questions.OrderBy(x => x.OrderIndex))
           .FirstOrDefaultAsync(q => q.Id == quizId, ct);

    public Task<Quiz?> GetWithQuestionsReadOnlyAsync(Guid quizId, CancellationToken ct = default) =>
        Set.AsNoTracking()
           .Include(q => q.Questions.OrderBy(x => x.OrderIndex))
           .FirstOrDefaultAsync(q => q.Id == quizId, ct);

    public async Task<IReadOnlyList<QuizListRow>> GetListByOwnerAsync(Guid ownerId, CancellationToken ct = default)
    {
        // Testler, soru sayıları ve sahibinin son denemesi tek sorguda; puan yüzde olarak hesaplanır
        var attempts = Context.QuizAttempts.AsNoTracking().Where(a => a.UserId == ownerId);
        return await Set.AsNoTracking()
            .Where(q => q.OwnerId == ownerId)
            .OrderByDescending(q => q.CreatedAt)
            .Select(q => new QuizListRow(
                q.Id,
                q.DocumentId,
                q.Title,
                q.Document.Title,
                q.Questions.Count,
                q.Status,
                attempts.Where(a => a.QuizId == q.Id)
                        .OrderByDescending(a => a.CompletedAt)
                        .Select(a => a.TotalQuestions == 0 ? 0 : (int?)Math.Round((double)a.CorrectCount * 100 / a.TotalQuestions))
                        .FirstOrDefault(),
                attempts.Count(a => a.QuizId == q.Id),
                q.CreatedAt))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Quiz>> GetByOwnerAsync(Guid ownerId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
                 .Where(q => q.OwnerId == ownerId)
                 .Include(q => q.Questions)
                 .OrderByDescending(q => q.CreatedAt)
                 .ToListAsync(ct);

    public Task<int> GetDailyCountAsync(Guid userId, DateTime dateUtc, CancellationToken ct = default)
    {
        var startOfDay = dateUtc.Date;
        var endOfDay = startOfDay.AddDays(1);
        return Set.CountAsync(q => q.OwnerId == userId && q.CreatedAt >= startOfDay && q.CreatedAt < endOfDay, ct);
    }
}

public interface IQuizAttemptRepository : IGenericRepository<QuizAttempt>
{
    Task<IReadOnlyList<QuizAttempt>> GetHistoryByQuizAsync(Guid quizId, Guid userId, CancellationToken ct = default);
}

public class QuizAttemptRepository : GenericRepository<QuizAttempt>, IQuizAttemptRepository
{
    public QuizAttemptRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<QuizAttempt>> GetHistoryByQuizAsync(Guid quizId, Guid userId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
                 .Where(a => a.QuizId == quizId && a.UserId == userId)
                 .OrderByDescending(a => a.CompletedAt)
                 .ToListAsync(ct);
}

// ---- FG-7: İşbirlikçi Ağ Repositories ----

public interface IFriendshipRepository : IGenericRepository<Friendship>
{
    Task<Friendship?> FindRelationshipAsync(Guid userA, Guid userB, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> GetFriendIdsAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<Friendship>> GetFriendsAndPendingAsync(Guid userId, CancellationToken ct = default);
    Task<bool> AreFriendsAsync(Guid userA, Guid userB, CancellationToken ct = default);
}

public class FriendshipRepository : GenericRepository<Friendship>, IFriendshipRepository
{
    public FriendshipRepository(AppDbContext context) : base(context) { }

    public Task<Friendship?> FindRelationshipAsync(Guid userA, Guid userB, CancellationToken ct = default) =>
        Set.Include(f => f.Requester)
           .Include(f => f.Addressee)
           .FirstOrDefaultAsync(f =>
                (f.RequesterId == userA && f.AddresseeId == userB) ||
                (f.RequesterId == userB && f.AddresseeId == userA), ct);

    public async Task<IReadOnlyList<Guid>> GetFriendIdsAsync(Guid userId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
                 .Where(f => f.Status == FriendshipStatus.Accepted && (f.RequesterId == userId || f.AddresseeId == userId))
                 .Select(f => f.RequesterId == userId ? f.AddresseeId : f.RequesterId)
                 .ToListAsync(ct);

    public async Task<IReadOnlyList<Friendship>> GetFriendsAndPendingAsync(Guid userId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
                 .Include(f => f.Requester)
                 .Include(f => f.Addressee)
                 .Where(f => f.RequesterId == userId || f.AddresseeId == userId)
                 .ToListAsync(ct);

    public Task<bool> AreFriendsAsync(Guid userA, Guid userB, CancellationToken ct = default) =>
        Set.AnyAsync(f => f.Status == FriendshipStatus.Accepted &&
            ((f.RequesterId == userA && f.AddresseeId == userB) || (f.RequesterId == userB && f.AddresseeId == userA)), ct);
}

public interface IStudyGroupRepository : IGenericRepository<StudyGroup>
{
    Task<StudyGroup?> GetByInviteCodeAsync(string code, CancellationToken ct = default);
    Task<StudyGroup?> GetWithMembersAsync(Guid groupId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> GetUserGroupIdsAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<StudyGroup>> GetUserGroupsAsync(Guid userId, CancellationToken ct = default);
    Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default);
}

public class StudyGroupRepository : GenericRepository<StudyGroup>, IStudyGroupRepository
{
    public StudyGroupRepository(AppDbContext context) : base(context) { }

    public Task<StudyGroup?> GetByInviteCodeAsync(string code, CancellationToken ct = default) =>
        Set.Include(g => g.Members)
           .FirstOrDefaultAsync(g => g.InviteCode == code, ct);

    public Task<StudyGroup?> GetWithMembersAsync(Guid groupId, CancellationToken ct = default) =>
        Set.Include(g => g.Members).ThenInclude(m => m.User)
           .FirstOrDefaultAsync(g => g.Id == groupId, ct);

    public async Task<IReadOnlyList<Guid>> GetUserGroupIdsAsync(Guid userId, CancellationToken ct = default) =>
        await Context.GroupMembers.AsNoTracking()
                     .Where(m => m.UserId == userId)
                     .Select(m => m.GroupId)
                     .ToListAsync(ct);

    public async Task<IReadOnlyList<StudyGroup>> GetUserGroupsAsync(Guid userId, CancellationToken ct = default) =>
        await Set.AsNoTracking()
                 .Where(g => g.Members.Any(m => m.UserId == userId))
                 .Include(g => g.Members)
                 .ToListAsync(ct);

    public Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken ct = default) =>
        Context.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, ct);
}

public interface ISharedContentRepository : IGenericRepository<SharedContent>
{
    Task<SharedContent?> GetByContentAsync(SharedContentType type, Guid contentId, CancellationToken ct = default);
    Task<IReadOnlyList<SharedContent>> GetFeedAsync(
        Guid userId,
        IReadOnlyList<Guid> friendIds,
        IReadOnlyList<Guid> groupIds,
        DateTime? cursorDate,
        Guid? cursorId,
        int limit,
        CancellationToken ct = default);

    /// <summary>Akıştaki her içeriğin öğe sayısı: destede kart, testte soru sayısı (özetler için 0). Anahtar ContentId'dir.</summary>
    Task<IReadOnlyDictionary<Guid, int>> GetItemCountsAsync(IReadOnlyCollection<SharedContent> shares, CancellationToken ct = default);
}

public class SharedContentRepository : GenericRepository<SharedContent>, ISharedContentRepository
{
    public SharedContentRepository(AppDbContext context) : base(context) { }

    public Task<SharedContent?> GetByContentAsync(SharedContentType type, Guid contentId, CancellationToken ct = default) =>
        Set.Include(s => s.Owner)
           .Include(s => s.Group)
           .FirstOrDefaultAsync(s => s.ContentType == type && s.ContentId == contentId && !s.IsRemoved, ct);

    public async Task<IReadOnlyList<SharedContent>> GetFeedAsync(
        Guid userId,
        IReadOnlyList<Guid> friendIds,
        IReadOnlyList<Guid> groupIds,
        DateTime? cursorDate,
        Guid? cursorId,
        int limit,
        CancellationToken ct = default)
    {
        // Yetki filtresi: Public HERKESE, Friends ARKADAŞLARA, Group GRUP ÜYELERİNE, Private SADECE SAHİBİNE
        var query = Set.AsNoTracking()
            .Include(s => s.Owner)
            .Where(s => !s.IsRemoved && !s.IsUnderReview)
            .Where(s =>
                s.OwnerId == userId ||
                s.Privacy == PrivacyLevel.Public ||
                (s.Privacy == PrivacyLevel.Friends && friendIds.Contains(s.OwnerId)) ||
                (s.Privacy == PrivacyLevel.Group && s.GroupId.HasValue && groupIds.Contains(s.GroupId.Value)));

        // İmleç tabanlı sayfalama (cursor-based pagination)
        if (cursorDate.HasValue && cursorId.HasValue)
        {
            query = query.Where(s => s.CreatedAt < cursorDate.Value ||
                                    (s.CreatedAt == cursorDate.Value && s.Id.CompareTo(cursorId.Value) < 0));
        }

        return await query
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.Id)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> GetItemCountsAsync(IReadOnlyCollection<SharedContent> shares, CancellationToken ct = default)
    {
        var deckIds = shares.Where(s => s.ContentType == SharedContentType.FlashcardDeck).Select(s => s.ContentId).Distinct().ToList();
        var quizIds = shares.Where(s => s.ContentType == SharedContentType.Quiz).Select(s => s.ContentId).Distinct().ToList();
        var counts = new Dictionary<Guid, int>();

        // Sayfadaki tüm desteler ve testler için tek sorgu (öğe başına ayrı sorgu yapılmaz)
        if (deckIds.Count > 0)
        {
            var deckCounts = await Context.Flashcards.AsNoTracking()
                .Where(c => deckIds.Contains(c.DeckId))
                .GroupBy(c => c.DeckId)
                .Select(g => new { Id = g.Key, Count = g.Count() })
                .ToListAsync(ct);
            foreach (var d in deckCounts) counts[d.Id] = d.Count;
        }

        if (quizIds.Count > 0)
        {
            var quizCounts = await Context.QuizQuestions.AsNoTracking()
                .Where(q => quizIds.Contains(q.QuizId))
                .GroupBy(q => q.QuizId)
                .Select(g => new { Id = g.Key, Count = g.Count() })
                .ToListAsync(ct);
            foreach (var q in quizCounts) counts[q.Id] = q.Count;
        }

        return counts;
    }
}

// ---- Hafta 8: Aralıklı tekrar (Leitner) ----

/// <summary>Tekrar listesindeki kart. Box ve DueAt yeni kartlarda 1 ve null'dır.</summary>
public record DueCardRow(Guid CardId, Guid DeckId, string DeckTitle, string Front, string Back, int Box, DateTime? DueAt, bool IsNew);

/// <summary>Deste tekrar özeti. BoxCounts[0] = 1. kutu ... BoxCounts[4] = 5. kutu (yeni kartlar dahil değil).</summary>
public record DeckReviewStatsRow(int TotalCards, int NewCards, int DueNow, IReadOnlyList<int> BoxCounts, DateTime? NextDueAt);

/// <summary>Günlük hatırlatma için: tekrar zamanı gelmiş kartı olan kullanıcı ve kart sayısı.</summary>
public record DueReminderRow(Guid UserId, int DueCount);

public interface IFlashcardReviewRepository : IGenericRepository<FlashcardReviewState>
{
    Task<FlashcardReviewState?> GetStateAsync(Guid userId, Guid cardId, CancellationToken ct = default);
    Task<IReadOnlyList<DueCardRow>> GetDueCardsAsync(Guid userId, Guid? deckId, DateTime nowUtc, int limit, CancellationToken ct = default);
    Task<DeckReviewStatsRow> GetDeckStatsAsync(Guid userId, Guid deckId, DateTime nowUtc, CancellationToken ct = default);
    Task<IReadOnlyList<DueReminderRow>> GetDueRemindersAsync(DateTime nowUtc, CancellationToken ct = default);
}

public class FlashcardReviewRepository : GenericRepository<FlashcardReviewState>, IFlashcardReviewRepository
{
    public FlashcardReviewRepository(AppDbContext context) : base(context) { }

    public Task<FlashcardReviewState?> GetStateAsync(Guid userId, Guid cardId, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(s => s.UserId == userId && s.FlashcardId == cardId, ct);

    public async Task<IReadOnlyList<DueCardRow>> GetDueCardsAsync(
        Guid userId, Guid? deckId, DateTime nowUtc, int limit, CancellationToken ct = default)
    {
        var cards = Context.Flashcards.AsNoTracking().Where(c => c.Deck.OwnerId == userId);
        if (deckId is not null)
            cards = cards.Where(c => c.DeckId == deckId);

        // Kartlar kullanıcının ilerleme kayıtlarıyla LEFT JOIN edilir; kaydı olmayan kart "yeni"dir.
        // Önce tekrar zamanı en çok geçmiş kartlar, ardından yeni kartlar deste ve deste içi sırasıyla gelir.
        var query =
            from c in cards
            join s in Set.AsNoTracking().Where(s => s.UserId == userId) on c.Id equals s.FlashcardId into states
            from s in states.DefaultIfEmpty()
            where s == null || s.DueAt <= nowUtc
            orderby s == null ? 1 : 0, s == null ? (DateTime?)null : s.DueAt, c.Deck.CreatedAt, c.OrderIndex
            select new DueCardRow(
                c.Id, c.DeckId, c.Deck.Title, c.Front, c.Back,
                s == null ? 1 : s.Box,
                s == null ? (DateTime?)null : s.DueAt,
                s == null);

        return await query.Take(limit).ToListAsync(ct);
    }

    public async Task<DeckReviewStatsRow> GetDeckStatsAsync(Guid userId, Guid deckId, DateTime nowUtc, CancellationToken ct = default)
    {
        var totalCards = await Context.Flashcards.CountAsync(c => c.DeckId == deckId, ct);

        var states = Set.AsNoTracking().Where(s => s.UserId == userId && s.Flashcard.DeckId == deckId);
        var perBox = await states.GroupBy(s => s.Box)
            .Select(g => new { Box = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        var dueReviewed = await states.CountAsync(s => s.DueAt <= nowUtc, ct);
        var nextDue = await states.Where(s => s.DueAt > nowUtc).MinAsync(s => (DateTime?)s.DueAt, ct);

        var boxCounts = new int[5];
        foreach (var row in perBox)
            boxCounts[Math.Clamp(row.Box, 1, 5) - 1] += row.Count;

        var newCards = Math.Max(0, totalCards - boxCounts.Sum());
        return new DeckReviewStatsRow(totalCards, newCards, dueReviewed + newCards, boxCounts, nextDue);
    }

    public async Task<IReadOnlyList<DueReminderRow>> GetDueRemindersAsync(DateTime nowUtc, CancellationToken ct = default) =>
        await Set.AsNoTracking()
            .Where(s => s.DueAt <= nowUtc)
            .GroupBy(s => s.UserId)
            .Select(g => new DueReminderRow(g.Key, g.Count()))
            .ToListAsync(ct);
}

// ---- FG-8: Şikâyet ve Moderasyon Repositories ----

public interface IContentReportRepository : IGenericRepository<ContentReport>
{
    Task<IReadOnlyList<ContentReport>> GetOpenReportsAsync(CancellationToken ct = default);
    Task<int> CountRecentReportsByUserAsync(Guid userId, DateTime since, CancellationToken ct = default);
    Task<int> GetReportCountForContentAsync(Guid sharedContentId, CancellationToken ct = default);
    Task<bool> HasUserReportedAsync(Guid userId, Guid sharedContentId, CancellationToken ct = default);
}

public class ContentReportRepository : GenericRepository<ContentReport>, IContentReportRepository
{
    public ContentReportRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<ContentReport>> GetOpenReportsAsync(CancellationToken ct = default) =>
        await Set.AsNoTracking()
                 .Where(r => r.Status == ReportStatus.Open || r.Status == ReportStatus.UnderReview)
                 .Include(r => r.Reporter)
                 .Include(r => r.SharedContent)
                 .OrderByDescending(r => r.CreatedAt)
                 .ToListAsync(ct);

    public Task<int> CountRecentReportsByUserAsync(Guid userId, DateTime since, CancellationToken ct = default) =>
        Set.CountAsync(r => r.ReporterId == userId && r.CreatedAt >= since, ct);

    public Task<int> GetReportCountForContentAsync(Guid sharedContentId, CancellationToken ct = default) =>
        Set.CountAsync(r => r.SharedContentId == sharedContentId, ct);

    public Task<bool> HasUserReportedAsync(Guid userId, Guid sharedContentId, CancellationToken ct = default) =>
        Set.AnyAsync(r => r.ReporterId == userId && r.SharedContentId == sharedContentId, ct);
}

public interface INotificationRepository : IGenericRepository<Notification>
{
    Task<IReadOnlyList<Notification>> GetByUserAsync(Guid userId, int limit = 50, CancellationToken ct = default);
    Task MarkAllAsReadAsync(Guid userId, CancellationToken ct = default);
}

public class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    public NotificationRepository(AppDbContext context) : base(context) { }

    public async Task<IReadOnlyList<Notification>> GetByUserAsync(Guid userId, int limit = 50, CancellationToken ct = default) =>
        await Set.AsNoTracking()
                 .Where(n => n.UserId == userId)
                 .OrderByDescending(n => n.CreatedAt)
                 .Take(limit)
                 .ToListAsync(ct);

    public async Task MarkAllAsReadAsync(Guid userId, CancellationToken ct = default)
    {
        var unread = await Set.Where(n => n.UserId == userId && !n.IsRead).ToListAsync(ct);
        foreach (var n in unread)
        {
            n.IsRead = true;
        }
    }
}

public interface IAdminActionRepository : IGenericRepository<AdminAction>
{
}

public class AdminActionRepository : GenericRepository<AdminAction>, IAdminActionRepository
{
    public AdminActionRepository(AppDbContext context) : base(context) { }
}

// ---- FG-7: Telefon bildirimi cihazları ----
public interface IDeviceTokenRepository : IGenericRepository<DeviceToken>
{
    Task<DeviceToken?> GetByTokenAsync(string token, CancellationToken ct = default);
    Task<IReadOnlyList<DeviceToken>> GetByUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct = default);
    Task<int> RemoveByTokensAsync(IReadOnlyCollection<string> tokens, CancellationToken ct = default);
}

public class DeviceTokenRepository : GenericRepository<DeviceToken>, IDeviceTokenRepository
{
    public DeviceTokenRepository(AppDbContext context) : base(context) { }

    public Task<DeviceToken?> GetByTokenAsync(string token, CancellationToken ct = default) =>
        Set.FirstOrDefaultAsync(d => d.Token == token, ct);

    public async Task<IReadOnlyList<DeviceToken>> GetByUsersAsync(IReadOnlyCollection<Guid> userIds, CancellationToken ct = default) =>
        await Set.AsNoTracking().Where(d => userIds.Contains(d.UserId)).ToListAsync(ct);

    public async Task<int> RemoveByTokensAsync(IReadOnlyCollection<string> tokens, CancellationToken ct = default)
    {
        var stale = await Set.Where(d => tokens.Contains(d.Token)).ToListAsync(ct);
        Set.RemoveRange(stale);
        return stale.Count;
    }
}

/// <summary>Birden fazla repository üzerindeki değişiklikleri tek işlemde kaydeder.</summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    public UnitOfWork(AppDbContext context) => _context = context;
    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _context.SaveChangesAsync(ct);
}
