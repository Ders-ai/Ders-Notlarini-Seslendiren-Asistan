namespace SesliAsistan.Business.DTOs.Learning;

/// <summary>Tekrar oturumundaki kart. Yeni (hiç çalışılmamış) kartlarda Box = 1 ve DueAt = null'dır.</summary>
public record DueCardDto(Guid CardId, Guid DeckId, string DeckTitle, string Front, string Back, int Box, DateTime? DueAt, bool IsNew);

/// <summary>Karta verilen cevap: true = "Biliyorum", false = "Tekrar et".</summary>
public record SubmitReviewRequest(bool Correct);

public record ReviewResultDto(Guid CardId, int PreviousBox, int NewBox, DateTime NextDueAt, int IntervalDays);

/// <summary>
/// Deste için tekrar özeti. BoxCounts[0] = 1. kutu ... BoxCounts[4] = 5. kutu (yeni kartlar dahil değil).
/// MasteredPercent: 5. kutuya ulaşmış ("öğrenilmiş") kartların oranı.
/// </summary>
public record DeckReviewStatsDto(
    Guid DeckId,
    int TotalCards,
    int NewCards,
    int DueNow,
    IReadOnlyList<int> BoxCounts,
    double MasteredPercent,
    DateTime? NextDueAt);
