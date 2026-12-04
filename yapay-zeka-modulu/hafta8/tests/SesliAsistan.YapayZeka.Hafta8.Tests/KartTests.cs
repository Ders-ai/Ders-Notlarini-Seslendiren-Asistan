using FluentAssertions;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;
using SesliAsistan.YapayZeka.Hafta8.Kartlar;

namespace SesliAsistan.YapayZeka.Hafta8.Tests;

public class KartTests
{
    [Theory]
    [InlineData("çalışırken")]
    [InlineData("inceleyelim")]
    [InlineData("özelliklerini inceleyelim")]
    [InlineData("konuyu çalışırken")]
    [InlineData("karşılaştırır")]
    [InlineData("biçimidir")]
    [InlineData("kullanılarak")]
    [InlineData("gösterilmektedir")]
    [InlineData("hafta")]
    [InlineData("notları")]
    [InlineData("biçimidir öğrenciler")]
    public void TerimOlmayanlarElenir(string aday) => TerimFiltresi.TerimMi(aday).Should().BeFalse();

    [Theory]
    [InlineData("değişken")]
    [InlineData("mantık")]
    [InlineData("matematik")]
    [InlineData("prototip")]
    [InlineData("zincir")]
    [InlineData("bilgisayar")]
    [InlineData("bağlı liste")]
    [InlineData("ikili arama ağacı")]
    [InlineData("algoritma")]
    [InlineData("veri yapıları")]
    public void GercekTerimlerKalir(string terim) => TerimFiltresi.TerimMi(terim).Should().BeTrue();

    [Fact]
    public void TerimFiltresi_KalinYaziliTerimlereDokunmaz_SayiyiKorur()
    {
        var metin = "Öğrenciler konuyu çalışırken diziler ve bağlı listeler gibi yapıları karşılaştırır. " +
                    "Bağlı liste düğümlerden oluşur. Dizi ardışık bellek kullanır. Ağaç hiyerarşik bir yapıdır.";
        var filtre = new TerimFiltresi(new KeyTermExtractor());
        var terimler = filtre.ExtractKeyTerms(metin, "Veri Yapıları", maxTerms: 5);
        terimler.Should().HaveCountLessThanOrEqualTo(5);
        terimler.Select(t => t.Term).Should().NotContain(t => t.Contains("çalışırken") || t == "karşılaştırır" || t == "konuyu");
    }

    [Theory]
    [InlineData("Graf", "Graf, düğümler ve kenarlardan oluşan yapıyı ifade eder.")]
    [InlineData("Rekürsiyon", "Rekürsiyon, bir fonksiyonun kendini çağırması anlamına gelir.")]
    [InlineData("LIFO", "Son giren ilk çıkar ilkesi LIFO olarak bilinir.")]
    [InlineData("Karmaşıklık", "Karmaşıklık, algoritmanın kaynak ihtiyacı demektir.")]
    public void YeniKaliplarlaTanimBulunurVeGuvenilirSayilir(string terim, string tanimCumlesi)
    {
        var metin = $"{terim} konusu önemlidir ve {terim.ToLowerInvariant()} sık kullanılır. {tanimCumlesi} Başka bir {terim} örneği verilecek";
        var eski = new DefinitionMatcher().FindDefinition(terim, metin);
        var yeni = new GenisTanimEslestirici(new DefinitionMatcher()).FindDefinition(terim, metin);

        yeni.Should().Be(tanimCumlesi);
        new GenisKartGuvenDegerlendirici().Degerlendir(terim, yeni, metin).NeedsReview.Should().BeFalse();
        // Uygulamadaki eşleştirici "-dır" ekine takılıp "... konusu önemlidir" cümlesini tanım sanıyordu
        eski.Should().NotBe(tanimCumlesi);
    }

    [Fact]
    public void EskiKalipBulunduysaDokunulmaz()
    {
        var metin = "Yığın: son giren ilk çıkar yapısı\nYığın ayrıca bellek alanı anlamına gelir.";
        new GenisTanimEslestirici(new DefinitionMatcher()).FindDefinition("Yığın", metin).Should().Be("son giren ilk çıkar yapısı");
        var denir = "Son giren ilk çıkar yapısına yığın denir. Yığın ayrıca bellek alanı anlamına gelir.";
        new GenisTanimEslestirici(new DefinitionMatcher()).FindDefinition("yığın", denir).Should().Be("Son giren ilk çıkar yapısına yığın denir.");
    }

    [Fact]
    public void YeniKalipYoksaEskiSonucDoner()
    {
        var metin = "Öğrenciler bu konuyu çalışırken diziler ve ağaçlar gibi yapıları karşılaştırır.";
        new GenisTanimEslestirici(new DefinitionMatcher()).FindDefinition("diziler", metin)
            .Should().Be(new DefinitionMatcher().FindDefinition("diziler", metin));
    }
}
