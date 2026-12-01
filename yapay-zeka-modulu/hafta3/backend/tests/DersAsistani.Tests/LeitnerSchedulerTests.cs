using DersAsistani.Business.Learning;

namespace DersAsistani.Tests;

public class LeitnerSchedulerTests
{
    private static readonly DateTime Now = new(2026, 11, 25, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(1, 2, 2)]
    [InlineData(2, 3, 4)]
    [InlineData(3, 4, 8)]
    [InlineData(4, 5, 16)]
    public void Dogru_cevap_karti_bir_ust_kutuya_tasir_ve_araligi_iki_katina_cikarir(int box, int expectedBox, int expectedDays)
    {
        var outcome = LeitnerScheduler.Review(box, correct: true, Now);

        Assert.Equal(box, outcome.PreviousBox);
        Assert.Equal(expectedBox, outcome.NewBox);
        Assert.Equal(expectedDays, outcome.IntervalDays);
        Assert.Equal(Now.AddDays(expectedDays), outcome.NextDueAt);
        Assert.False(outcome.Lapsed);
    }

    [Fact]
    public void Besinci_kutudaki_kart_dogru_cevapta_besinci_kutuda_kalir()
    {
        var outcome = LeitnerScheduler.Review(5, correct: true, Now);

        Assert.Equal(5, outcome.NewBox);
        Assert.Equal(16, outcome.IntervalDays);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    [InlineData(5, true)]
    public void Yanlis_cevap_karti_birinci_kutuya_dondurur_ve_ertesi_gun_sorar(int box, bool expectedLapse)
    {
        var outcome = LeitnerScheduler.Review(box, correct: false, Now);

        Assert.Equal(1, outcome.NewBox);
        Assert.Equal(Now.AddDays(1), outcome.NextDueAt);
        Assert.Equal(expectedLapse, outcome.Lapsed);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(9, 5)]
    public void Gecersiz_kutu_numarasi_1_5_araligina_cekilir(int box, int expectedPrevious)
    {
        var outcome = LeitnerScheduler.Review(box, correct: false, Now);

        Assert.Equal(expectedPrevious, outcome.PreviousBox);
    }

    [Theory]
    [InlineData(10, 16, 6)]   // bugün 16:00'dan önce → bugün
    [InlineData(17, 16, 23)]  // 16:00 geçti → yarın
    [InlineData(16, 16, 24)]  // tam saatinde → yarın (aynı gün iki kez gönderilmez)
    public void Hatirlatma_bir_sonraki_ayarlanan_saatte_calisir(int nowHour, int runHour, int expectedHours)
    {
        var now = new DateTime(2026, 11, 25, nowHour, 0, 0, DateTimeKind.Utc);

        Assert.Equal(TimeSpan.FromHours(expectedHours), ReviewReminderWorker.DelayUntilNextRun(now, runHour));
    }
}
