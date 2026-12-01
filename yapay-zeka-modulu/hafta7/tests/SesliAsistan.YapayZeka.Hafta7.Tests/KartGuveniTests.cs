using FluentAssertions;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;

namespace SesliAsistan.YapayZeka.Hafta7.Tests;

public class KartGuveniTests
{
    private readonly KartGuvenDegerlendirici _d = new();

    [Theory]
    [InlineData("Dizi", "Dizi, aynı türden elemanların ardışık tutulduğu yapıdır.")]
    [InlineData("Yığın", "Son giren elemanın ilk çıktığı yapıya yığın denir.")]
    [InlineData("Kuyruk", "Bu yapı kuyruk olarak adlandırılır.")]
    public void KaliptanGelenTanim_GuvenilirSayilir(string terim, string tanim)
    {
        var s = _d.Degerlendir(terim, tanim, tanim);
        s.Kaynak.Should().Be(TanimKaynagi.Kalip);
        s.NeedsReview.Should().BeFalse();
    }

    [Fact]
    public void IkiNoktaKalibi_GuvenilirSayilir()
    {
        var metin = "Giriş\nAlgoritma: Bir problemi çözmek için izlenen adımlar\nDevam.";
        _d.Degerlendir("Algoritma", "Bir problemi çözmek için izlenen adımlar.", metin).NeedsReview.Should().BeFalse();
    }

    [Fact]
    public void TerimCumlesi_DuzenlemeOnerilir()
    {
        var s = _d.Degerlendir("diziler", "Öğrenciler bu konuyu çalışırken diziler ve ağaçlar gibi yapıları karşılaştırır.", "...");
        s.Kaynak.Should().Be(TanimKaynagi.TerimCumlesi);
        s.NeedsReview.Should().BeTrue();
    }

    [Fact]
    public void TanimYoksa_SabitYedekVeDuzenlemeOnerilir()
    {
        var s = _d.Degerlendir("graf", null, "metin");
        s.Kaynak.Should().Be(TanimKaynagi.SabitYedek);
        s.NeedsReview.Should().BeTrue();
    }

    [Fact]
    public void GuvenliKartUretici_UygulamaKoduylaKartUretipIsaretler()
    {
        var metin = "Veri yapıları, bilgisayar belleğindeki verilerin düzenlenme biçimidir. " +
                    "Öğrenciler bu konuyu çalışırken diziler, bağlı listeler ve ağaçlar gibi yapıları karşılaştırır.";
        var kartlar = new GuvenliKartUretici(new KeyTermExtractor(), new DefinitionMatcher(), _d).Uret("Veri Yapıları", metin);
        kartlar.Should().NotBeEmpty();
        kartlar.Should().Contain(k => k.NeedsReview).And.Contain(k => !k.NeedsReview);
        kartlar.Select(k => k.OrderIndex).Should().BeInAscendingOrder();
        kartlar.Where(k => k.Kaynak == TanimKaynagi.Kalip).Should().OnlyContain(k => !k.NeedsReview);
    }

    [Fact]
    public void GuvenliKartUretici_TerimYoksaBaslikKartiUretir()
    {
        var kartlar = new GuvenliKartUretici(new KeyTermExtractor(), new DefinitionMatcher(), _d).Uret("Boş Bölüm", "");
        kartlar.Should().ContainSingle().Which.NeedsReview.Should().BeTrue();
    }
}
