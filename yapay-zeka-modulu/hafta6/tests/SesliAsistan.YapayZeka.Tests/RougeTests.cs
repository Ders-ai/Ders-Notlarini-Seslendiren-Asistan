using FluentAssertions;
using SesliAsistan.YapayZeka.Olcum;

namespace SesliAsistan.YapayZeka.Tests;

public class RougeTests
{
    [Fact]
    public void AyniMetin_TamPuanVerir()
    {
        var m = "Hücre canlıların en küçük yapı birimidir.";
        Rouge.Rouge1(m, m).F1.Should().BeApproximately(1.0, 1e-9);
        Rouge.RougeL(m, m).F1.Should().BeApproximately(1.0, 1e-9);
    }

    [Fact]
    public void OrtakKelimeYoksa_SifirDoner()
    {
        Rouge.Rouge1("elma armut", "kalem defter").F1.Should().Be(0);
        Rouge.RougeL("", "kalem defter").F1.Should().Be(0);
    }

    [Fact]
    public void Rouge1_BilinenOrnek()
    {
        // aday: a b c d (4), referans: a b e (3), ortak: a b (2) => P=0.5, R=0.667, F1=0.571
        var s = Rouge.Rouge1(new[] { "a", "b", "c", "d" }, new[] { "a", "b", "e" });
        s.Kesinlik.Should().BeApproximately(0.5, 1e-9);
        s.Duyarlilik.Should().BeApproximately(2.0 / 3, 1e-9);
        s.F1.Should().BeApproximately(4.0 / 7, 1e-9);
    }

    [Fact]
    public void Rouge1_TekrarlananKelimeleriKirpar()
    {
        // "a a a" ile "a b" arasında ortak sayısı 1 olmalı (3 değil)
        Rouge.Rouge1(new[] { "a", "a", "a" }, new[] { "a", "b" }).Kesinlik.Should().BeApproximately(1.0 / 3, 1e-9);
    }

    [Fact]
    public void RougeL_SiraOnemlidir()
    {
        // LCS(a b c d, a c b d) = 3
        Rouge.Lcs(new[] { "a", "b", "c", "d" }, new[] { "a", "c", "b", "d" }).Should().Be(3);
        Rouge.RougeL(new[] { "a", "b", "c", "d" }, new[] { "a", "c", "b", "d" }).F1.Should().BeApproximately(0.75, 1e-9);
    }

    [Fact]
    public void KokBulma_TurkceEkleriEslestirir()
    {
        var aday = "Hücrenin zarı seçici geçirgendir.";
        var referans = "Hücre zarı seçici geçirgen yapıdadır.";
        Rouge.Rouge1(aday, referans, kok: true).F1.Should().BeGreaterThan(Rouge.Rouge1(aday, referans, kok: false).F1);
    }

    [Fact]
    public void BuyukKucukHarf_TurkceKurallaIndirgenir()
    {
        Rouge.Parcala("IŞIK İzmir", kok: false).Should().Equal("ışık", "izmir");
    }
}
