using FluentAssertions;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;

namespace SesliAsistan.YapayZeka.Hafta7.Tests;

public class KartDuzeltmeTests
{
    private static KartDuzeltmesi D(string terim, string yeni, string eski = "eski tanım") =>
        new(terim, eski, yeni, TanimKaynagi.TerimCumlesi, DateTimeOffset.UnixEpoch);

    [Fact]
    public async Task Depo_KaydedipGeriOkur_DegismeyenTanimiAtlar()
    {
        var yol = Path.Combine(Path.GetTempPath(), $"duz_{Guid.NewGuid():N}", "d.jsonl");
        try
        {
            var depo = new JsonlKartDuzeltmeDeposu(yol);
            await depo.KaydetAsync(D("Graf", "Düğüm ve kenarlardan oluşan yapıyı ifade eder."));
            await depo.KaydetAsync(D("Ağaç", "aynı", eski: "aynı"));
            await File.AppendAllTextAsync(yol, "{bozuk satır\n");
            var hepsi = await depo.TumuAsync();
            hepsi.Should().ContainSingle().Which.Terim.Should().Be("Graf");
        }
        finally { Directory.Delete(Path.GetDirectoryName(yol)!, true); }
    }

    [Fact]
    public async Task Depo_DosyaYoksaBosDoner()
        => (await new JsonlKartDuzeltmeDeposu("/tmp/olmayan_" + Guid.NewGuid()).TumuAsync()).Should().BeEmpty();

    [Fact]
    public void KalipAdaylari_TekrarEdenYeniIfadeleriBulur()
    {
        var adaylar = KalipAdayCikarici.Cikar(new[]
        {
            D("Graf", "Düğüm ve kenarlardan oluşan yapıyı ifade eder."),
            D("Ağaç", "Hiyerarşik ve döngüsüz bir graf yapısını ifade eder."),
            D("Ağaç", "Kökten başlayan hiyerarşik yapıyı ifade eder."), // aynı terim iki kez sayılmaz
            D("Yığın", "Son giren ilk çıkar mantığıyla çalışan yapıdır."),   // zaten bilinen kalıp
            D("Kuyruk", "İlk giren ilk çıkar mantığıyla çalışan bir yapı olarak bilinir.")
        });
        adaylar.Should().ContainSingle();
        adaylar[0].Ifade.Should().Be("ifade eder");
        adaylar[0].Sayi.Should().Be(2);
        adaylar[0].OrnekTerimler.Should().BeEquivalentTo("Graf", "Ağaç");
    }

    [Theory]
    [InlineData("Kısa", null)]
    [InlineData("Bu yapıya yığın denir.", null)]
    [InlineData("Bellekte ardışık tutulan yapıdır.", null)]
    [InlineData("İki düğüm arasındaki bağlantı anlamına gelir.", "anlamına gelir")]
    public void SonOgek(string tanim, string? beklenen) => KalipAdayCikarici.SonOgek(tanim).Should().Be(beklenen);
}
