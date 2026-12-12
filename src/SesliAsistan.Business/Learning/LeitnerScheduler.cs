namespace SesliAsistan.Business.Learning;

/// <summary>
/// Leitner kutu sistemi (Leitner, 1972). Kartlar 5 kutuda tutulur; her kutunun tekrar aralığı
/// bir öncekinin iki katıdır (1, 2, 4, 8, 16 gün).
/// <list type="bullet">
/// <item>Doğru cevap: kart bir üst kutuya geçer (en fazla 5).</item>
/// <item>Yanlış cevap: kart 1. kutuya döner ve ertesi gün yeniden sorulur.</item>
/// </list>
/// Durumsuz ve saf bir sınıftır; zaman dışarıdan verilir, böylece birim testlerle doğrudan sınanır.
/// </summary>
public static class LeitnerScheduler
{
    public const int MinBox = 1;
    public const int MaxBox = 5;

    /// <summary>Kutu numarasına göre tekrar aralığı (gün). Index 0 kullanılmaz.</summary>
    private static readonly int[] IntervalDays = [0, 1, 2, 4, 8, 16];

    public static int GetIntervalDays(int box) => IntervalDays[Math.Clamp(box, MinBox, MaxBox)];

    public static LeitnerOutcome Review(int currentBox, bool correct, DateTime nowUtc)
    {
        var previous = Math.Clamp(currentBox, MinBox, MaxBox);
        var next = correct ? Math.Min(previous + 1, MaxBox) : MinBox;
        var interval = GetIntervalDays(next);
        return new LeitnerOutcome(previous, next, nowUtc.AddDays(interval), interval, Lapsed: !correct && previous > MinBox);
    }

    /// <summary>Günlük hatırlatmanın bir sonraki çalışma saatine kalan süre (bugünün saati geçtiyse yarın).</summary>
    public static TimeSpan DelayUntilNextRun(DateTime nowUtc, int hourUtc)
    {
        var next = nowUtc.Date.AddHours(Math.Clamp(hourUtc, 0, 23));
        if (next <= nowUtc) next = next.AddDays(1);
        return next - nowUtc;
    }
}

/// <param name="Lapsed">Üst kutulardaki bir kart unutulup 1. kutuya döndüyse true.</param>
public readonly record struct LeitnerOutcome(int PreviousBox, int NewBox, DateTime NextDueAt, int IntervalDays, bool Lapsed);
