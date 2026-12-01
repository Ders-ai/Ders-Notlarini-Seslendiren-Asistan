using DersAsistani.Entities.Enums;

namespace DersAsistani.Entities.Dtos;

// ---- Bilgi kartı desteleri ----

public record CreateDeckRequest(string Title, Guid? DocumentId);

public record CreateFlashcardRequest(string Front, string Back);

public record FlashcardDto(Guid Id, string Front, string Back, int Order);

public record DeckDto(Guid Id, string Title, Guid? DocumentId, Visibility Visibility, int CardCount, DateTime CreatedAt);

public record DeckDetailDto(Guid Id, string Title, Guid? DocumentId, Visibility Visibility, IReadOnlyList<FlashcardDto> Cards);

// ---- Aralıklı tekrar (Leitner) ----

/// <summary>Tekrar oturumunda gösterilecek kart. IsNew: kullanıcı bu kartı daha önce hiç tekrar etmedi.</summary>
public record DueCardDto(Guid CardId, Guid DeckId, string DeckTitle, string Front, string Back, int Box, DateTime? DueAt, bool IsNew);

/// <summary>Kullanıcının karta verdiği cevap: Correct = "Biliyorum", false = "Tekrar et".</summary>
public record SubmitReviewRequest(bool Correct);

public record ReviewResultDto(Guid CardId, int PreviousBox, int NewBox, DateTime NextDueAt, int IntervalDays);

/// <summary>Deste için tekrar özeti. BoxCounts[0] = 1. kutu ... BoxCounts[4] = 5. kutu (yeni kartlar dahil değil).</summary>
public record DeckReviewStatsDto(
    Guid DeckId,
    int TotalCards,
    int NewCards,
    int DueNow,
    IReadOnlyList<int> BoxCounts,
    double MasteredPercent,
    DateTime? NextDueAt);

/// <summary>Günlük hatırlatma için: tekrar günü gelmiş kartı olan kullanıcı ve kart sayısı.</summary>
public record DueReminder(Guid UserId, int DueCount);
