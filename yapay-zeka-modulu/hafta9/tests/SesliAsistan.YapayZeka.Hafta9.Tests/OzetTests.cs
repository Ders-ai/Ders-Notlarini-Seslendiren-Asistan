using FluentAssertions;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Hafta9.Ozet;

namespace SesliAsistan.YapayZeka.Hafta9.Tests;

/// <summary>SummarizationService (ParagrafAgirlikliOzetleyici) için 3 senaryo.</summary>
public class OzetTests
{
    internal static IEnumerable<(string Ad, string Metin)> BesBelge() =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "ornek-metinler"), "*.txt")
            .OrderBy(f => f)
            .Select(f => (Path.GetFileNameWithoutExtension(f), File.ReadAllText(f)));

    [Fact]
    public void ParagrafBasiVeSonuCumleleriYuzdeYirmiBonusAlir()
    {
        var metin = BesBelge().First().Metin;
        var cumleler = ParagrafAgirlikliOzetleyici.Cumlele(metin);
        cumleler.Select(c => c.Paragraf).Distinct().Should().HaveCount(3);

        var bonussuz = new ParagrafAgirlikliOzetleyici(new ParagrafOzetAgirliklari { ParagrafBonusu = 0 }).Puanla(cumleler, null);
        var bonuslu = new ParagrafAgirlikliOzetleyici().Puanla(cumleler, null);

        for (int i = 0; i < cumleler.Count; i++)
        {
            var beklenen = cumleler[i].ParagrafBasi || cumleler[i].ParagrafSonu ? bonussuz[i] * 1.2 : bonussuz[i];
            bonuslu[i].Should().BeApproximately(beklenen, 1e-9, cumleler[i].Metin);
        }

        // Beş belgede kısa özete giren paragraf başı/sonu cümlesi sayısı bonusla artmalı
        int Sinir(ParagrafAgirlikliOzetleyici o) => BesBelge().Sum(b =>
        {
            var c = ParagrafAgirlikliOzetleyici.Cumlele(b.Metin);
            return o.Sec(c, null, SummaryLength.Short).Count(i => c[i].ParagrafBasi || c[i].ParagrafSonu);
        });
        var bonussuzSayi = Sinir(new ParagrafAgirlikliOzetleyici(new ParagrafOzetAgirliklari { ParagrafBonusu = 0 }));
        var bonusluSayi = Sinir(new ParagrafAgirlikliOzetleyici());
        bonusluSayi.Should().BeGreaterThan(bonussuzSayi);
    }

    [Fact]
    public void KisaOrtaDetayliOzetBesBelgedeTutarli()
    {
        var o = new ParagrafAgirlikliOzetleyici();
        var belgeler = BesBelge().ToList();
        belgeler.Should().HaveCount(5);

        foreach (var (ad, metin) in belgeler)
        {
            var cumleler = ParagrafAgirlikliOzetleyici.Cumlele(metin);
            var kisa = o.Sec(cumleler, null, SummaryLength.Short);
            var orta = o.Sec(cumleler, null, SummaryLength.Medium);
            var detay = o.Sec(cumleler, null, SummaryLength.Detailed);

            kisa.Should().NotBeEmpty(ad);
            kisa.Count.Should().BeLessThan(orta.Count, ad);
            orta.Count.Should().BeLessThan(detay.Count, ad);
            orta.Should().Contain(kisa, $"{ad}: kısa özetin her cümlesi orta özette de olmalı");
            detay.Should().Contain(orta, $"{ad}: orta özetin her cümlesi detaylı özette de olmalı");
            detay.Should().BeInAscendingOrder(ad);
            o.Ozetle(metin, null, SummaryLength.Short).Should().StartWith(cumleler[kisa[0]].Metin, ad);
        }
    }

    [Fact]
    public void BosMetinKorumasi()
    {
        var o = new ParagrafAgirlikliOzetleyici();
        foreach (var u in new[] { SummaryLength.Short, SummaryLength.Medium, SummaryLength.Detailed })
        {
            o.Ozetle("", "Başlık", u).Should().BeEmpty();
            o.Ozetle("   \n\n  \r\n ", null, u).Should().BeEmpty();
            o.Summarize(null!, u).Should().BeEmpty();
            o.Summarize("Tek cümle.", u).Should().Be("Tek cümle.");
        }
    }
}
