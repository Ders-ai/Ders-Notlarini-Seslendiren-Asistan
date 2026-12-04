using FluentAssertions;
using SesliAsistan.Business.Speech;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Hafta8.Ozet;

namespace SesliAsistan.YapayZeka.Hafta8.Tests;

public class OzetTests
{
    private const string Metin =
        "Veri yapıları, bilgisayar belleğindeki verilerin düzenlenme biçimidir. " +
        "Doğru veri yapısını seçmek programın hızını doğrudan etkiler. " +
        "Dizi, aynı türden elemanların bellekte ardışık olarak tutulduğu yapıdır. " +
        "Dizilerde bir elemana indeks ile sabit sürede erişilir. " +
        "Ancak diziye eleman eklemek ya da silmek, diğer elemanların kaydırılmasını gerektirebilir. " +
        "Bağlı liste, her düğümün bir sonraki düğümün adresini tuttuğu yapıdır. " +
        "Bağlı listede eleman ekleme ve silme işlemleri kolaydır. " +
        "Buna karşın bağlı listede bir elemana ulaşmak için baştan itibaren gezmek gerekir. " +
        "Yığın, son giren elemanın ilk çıktığı bir yapıdır. " +
        "Kuyruk ise ilk giren elemanın ilk çıktığı yapıdır. " +
        "Ağaç, düğümlerin hiyerarşik olarak bağlandığı doğrusal olmayan bir yapıdır.";

    [Fact]
    public void KisaOzet_KonuyuTanimlayanIlkCumleyiIcerir()
    {
        var yeni = new KonumAgirlikliOzetleyici().Ozetle(Metin, "Veri Yapıları", SummaryLength.Short);
        yeni.Should().Contain("Veri yapıları, bilgisayar belleğindeki verilerin düzenlenme biçimidir.");
        // Uygulamadaki özetleyici bu metinde ilk cümleyi seçmiyordu
        new TextRankSummarizer().Summarize(Metin, SummaryLength.Short).Should().NotContain("Veri yapıları, bilgisayar");
    }

    [Fact]
    public void AgirliklarSifirsa_UygulamadakiOzetleyiciyleAyniSonuc()
    {
        var sifir = new KonumAgirlikliOzetleyici(new OzetAgirliklari { IlkCumle = 0, BasCumleleri = 0, Baslik = 0 });
        foreach (var u in new[] { SummaryLength.Short, SummaryLength.Medium, SummaryLength.Detailed })
            sifir.Ozetle(Metin, "Veri Yapıları", u).Should().Be(new TextRankSummarizer().Summarize(Metin, u));
    }

    [Fact]
    public void BaslikKelimeleriniIcerenCumleOneCikar()
    {
        var o = new KonumAgirlikliOzetleyici(new OzetAgirliklari { IlkCumle = 0, BasCumleleri = 0, Baslik = 3 });
        o.Ozetle(Metin, "Kuyruk", SummaryLength.Short).Should().Contain("Kuyruk ise ilk giren");
    }

    [Fact]
    public void UzunlukOranlariVeSiraKorunur()
    {
        var o = new KonumAgirlikliOzetleyici();
        var cumleler = TextChunker.SplitIntoSentences(Metin);
        int Say(string s) => TextChunker.SplitIntoSentences(s).Count;
        Say(o.Ozetle(Metin, null, SummaryLength.Short)).Should().BeLessThanOrEqualTo(Say(o.Ozetle(Metin, null, SummaryLength.Medium)));
        Say(o.Ozetle(Metin, null, SummaryLength.Medium)).Should().BeLessThanOrEqualTo(Say(o.Ozetle(Metin, null, SummaryLength.Detailed)));

        var detay = TextChunker.SplitIntoSentences(o.Ozetle(Metin, null, SummaryLength.Detailed));
        detay.Select(c => cumleler.IndexOf(c)).Should().BeInAscendingOrder();
    }

    [Fact]
    public void BosVeTekCumle()
    {
        var o = new KonumAgirlikliOzetleyici();
        o.Ozetle("", null, SummaryLength.Short).Should().BeEmpty();
        o.Summarize("Tek cümle.", SummaryLength.Short).Should().Be("Tek cümle.");
    }
}
