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

    [Theory]
    [InlineData("dijitalleşmenin", "Dijitalleşme")]
    [InlineData("dijitalleşmesinin", "Dijitalleşme")]
    [InlineData("verilerini", "Veriler")]
    [InlineData("müşterilerin", "Müşteriler")]
    [InlineData("üretim araçlarının", "Üretim araçları")]
    [InlineData("performansını", "Performansı")]
    [InlineData("iiot", "IIoT")]
    [InlineData("algoritma", "Algoritma")]
    [InlineData("metin", "Metin")]
    [InlineData("veri yapıları", "Veri yapıları")]
    public void OnYuz_YalinHaldeVeOzgunYazimlaYazilir(string terim, string beklenen) =>
        KartOnYuzu.Duzelt(terim, "Sensörler IIoT ile bağlanır.").Should().Be(beklenen);

    [Fact]
    public void GuvenliKartUretici_NoktasizSlaytta_KartlarinArkasiFarkliVeKisadir()
    {
        var satirlar = new[]
        {
            "Üretim Araçlarının Verilerini Kaydetmek ve IIoT Destekli Öngörü Analitiği ile İzlemek",
            "Dijitalleşmenin Kurumsal Amacı Birim Satış Fiyatı ve Satılan Miktar ile Değişebilir",
            "Akıllı Robotlar ve Otonom Araçlar ile Tamamlanmış Ürünleri Elleçlemek ve Taşımak",
            "Müşterilerin Öngörülen Ödeme Performansı ile Acil Teslimat İhtiyacını Belirlemek",
            "Sensör Maliyeti ve Robot Maliyeti Son Yıllarda Hızla Azaldı ve Dönüşümü Hızlandırdı",
            "Dijital İkiz ile Sahada Çalışan Ürünlerin Ölçülen Performansını Karşılaştırmak"
        };
        var kartlar = new GuvenliKartUretici(new KeyTermExtractor(), new DefinitionMatcher(), _d).Uret("20 yy. Başları", string.Join("\n", satirlar));

        kartlar.Count.Should().BeGreaterThan(3);
        kartlar.Select(k => k.Back).Should().OnlyHaveUniqueItems();
        kartlar.Select(k => k.Front).Should().OnlyHaveUniqueItems().And.NotContain(f => f.EndsWith("menin"));
        kartlar.Should().OnlyContain(k => k.Back.Length <= 301 && !k.Back.Contains('\n'));
    }

    [Fact]
    public void GuvenliKartUretici_TerimYoksaBaslikKartiUretir()
    {
        var kartlar = new GuvenliKartUretici(new KeyTermExtractor(), new DefinitionMatcher(), _d).Uret("Boş Bölüm", "");
        kartlar.Should().ContainSingle().Which.NeedsReview.Should().BeTrue();
    }
}
