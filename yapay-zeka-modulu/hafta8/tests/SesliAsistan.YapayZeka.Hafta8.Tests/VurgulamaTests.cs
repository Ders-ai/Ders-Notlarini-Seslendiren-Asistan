using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.YapayZeka.Hafta7.Kota;
using SesliAsistan.YapayZeka.Hafta7.Ses;
using SesliAsistan.YapayZeka.Hafta8.Vurgulama;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta8.Tests;

public class VurgulamaTests
{
    private const string Metin = "Dizi ardışık bir yapıdır. Bağlı liste düğümlerden oluşur. Yığın son giren ilk çıkar mantığıyla çalışır.";

    [Fact]
    public void SesSuresi_Wav()
        => SesSuresi.Milisaniye(SesOrnekleri.Wav(2500)).Should().Be(2500);

    [Fact]
    public void SesSuresi_AzureBicimindeMp3_Id3EtiketliDahil()
    {
        SesSuresi.Milisaniye(SesOrnekleri.Mp3(125)).Should().Be(3000);        // 125 × 24 ms
        SesSuresi.Milisaniye(SesOrnekleri.Mp3(50, id3: true)).Should().Be(1200);
        SesSuresi.Milisaniye(new byte[] { 1, 2, 3 }).Should().Be(0);
    }

    [Fact]
    public void KelimeSinirlari_CumlelereEslenir()
    {
        var sinirlar = new List<KelimeSiniri>
        {
            new("Dizi", 50, 300), new("ardışık", 400, 400), new("bir", 850, 100), new("yapıdır", 1000, 500),
            new("Bağlı", 1900, 300), new("liste", 2250, 300), new("düğümlerden", 2600, 600), new("oluşur", 3250, 400),
            new("Yığın", 4100, 300), new("son", 4450, 200), new("çalışır", 6000, 450)
        };
        var z = CumleZamanlayici.KelimeSinirlarindan(Metin, sinirlar, 6600);

        z.Tahmini.Should().BeFalse();
        z.Cumleler.Should().HaveCount(3);
        z.Cumleler.Select(c => (c.BaslangicMs, c.BitisMs)).Should().Equal((0, 1900), (1900, 4100), (4100, 6600));
        z.CumleBul(2000).Should().Be(1);
        z.CumleBul(5000).Should().Be(2);
        z.CumleBul(9999).Should().Be(2);
    }

    [Fact]
    public void KelimeSinirlari_MetindeOlmayanKelimeAtlanir_SiraBozulmaz()
    {
        // Azure "3" sayısını "üç" olarak okuyup bildirebilir; metinde yoksa yok sayılır
        var z = CumleZamanlayici.KelimeSinirlarindan("Birinci cümle. Toplam 3 eleman var.",
            new[] { new KelimeSiniri("Birinci", 0, 300), new KelimeSiniri("üç", 1200, 200), new KelimeSiniri("Toplam", 900, 300), new KelimeSiniri("eleman", 1500, 300) },
            2200);
        z.Cumleler[1].BaslangicMs.Should().Be(900);
    }

    [Fact]
    public void Tahmin_SureyiKarakterOranindaDagitir_UcUcaEkler()
    {
        var z = CumleZamanlayici.Tahmin(Metin, 9000);
        z.Tahmini.Should().BeTrue();
        z.Cumleler.First().BaslangicMs.Should().Be(0);
        z.Cumleler.Last().BitisMs.Should().Be(9000);
        for (int i = 1; i < z.Cumleler.Count; i++) z.Cumleler[i].BaslangicMs.Should().Be(z.Cumleler[i - 1].BitisMs);
        // en uzun cümle en uzun süreyi alır
        z.Cumleler.MaxBy(c => c.BitisMs - c.BaslangicMs)!.Cumle.Should().StartWith("Yığın");
    }

    private sealed class SahteAzure : IAzureKonusmaIstemcisi
    {
        public Exception? Hata;
        public int Cagri;
        public Task<(byte[] Ses, IReadOnlyList<KelimeSiniri> Sinirlar)> SentezleAsync(string ssml, CancellationToken ct)
        {
            Cagri++;
            if (Hata is not null) throw Hata;
            IReadOnlyList<KelimeSiniri> s = new[] { new KelimeSiniri("Dizi", 0, 300), new KelimeSiniri("Bağlı", 1500, 300), new KelimeSiniri("Yığın", 3000, 300) };
            return Task.FromResult((SesOrnekleri.Mp3(200), s));
        }
    }

    private static KotaSayaci Kota(long sinir = 100_000) => new(
        new KotaOptions { AzureKarakter = new KotaTanimi { Sinir = sinir, Donem = KotaDonemi.Aylik } },
        NullLogger<KotaSayaci>.Instance, TimeProvider.System);

    private static Mock<ITtsProvider> Yedek()
    {
        var m = new Mock<ITtsProvider>();
        m.Setup(t => t.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SesOrnekleri.Wav(6000));
        return m;
    }

    [Fact]
    public async Task Azure_GercekZamanlamaVerirVeKotayaSayilir()
    {
        var kota = Kota();
        var azure = new SahteAzure();
        var yedek = Yedek();
        var tts = new YedekliZamanlamaliTts(azure, () => yedek.Object, kota, () => true, NullLogger.Instance);

        var s = await tts.SentezleAsync(Metin, "tr-TR-EmelNeural", 1m);

        s.Zamanlama.Tahmini.Should().BeFalse();
        s.Zamanlama.SureMs.Should().Be(4800);
        s.Zamanlama.Cumleler.Select(c => c.BaslangicMs).Should().Equal(0, 1500, 3000);
        kota.Durumlar().Single(d => d.Ad == KotaSayaci.Azure).Kullanilan.Should().Be(Metin.Length);
        yedek.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AzureHataVerirse_YedekSesVeTahminiZamanlama()
    {
        var kota = Kota();
        var azure = new SahteAzure { Hata = new SaglayiciKullanilamazException("Azure", "429", kotaDoldu: true) };
        var tts = new YedekliZamanlamaliTts(azure, () => Yedek().Object, kota, () => true, NullLogger.Instance);

        var s = await tts.SentezleAsync(Metin, "v", 1m);
        s.Zamanlama.Tahmini.Should().BeTrue();
        s.Zamanlama.SureMs.Should().Be(6000);
        kota.YeterliMi(KotaSayaci.Azure, 1).Should().BeFalse(); // 429 → ay sonuna kadar dolu

        await tts.SentezleAsync(Metin, "v", 1m);
        azure.Cagri.Should().Be(1); // ikinci istekte Azure denenmez
    }

    [Fact]
    public async Task AzureAnahtariYoksa_SdkCagrilmaz()
    {
        var azure = new SahteAzure();
        var s = await new YedekliZamanlamaliTts(azure, () => Yedek().Object, Kota(), () => false, NullLogger.Instance)
            .SentezleAsync(Metin, "v", 1m);
        azure.Cagri.Should().Be(0);
        s.Zamanlama.Tahmini.Should().BeTrue();
    }

    [Fact]
    public async Task VurgulamaliParcaliSes_HerParcaIcinZamanlamaSaklar()
    {
        var depo = new BellekDepo();
        var tts = new YedekliZamanlamaliTts(new SahteAzure(), () => Yedek().Object, Kota(), () => false, NullLogger.Instance);
        var servis = new VurgulamaliParcaliSesServisi(tts, depo,
            Options.Create(new ParcaliSesOptions { IlkParcaUzunlugu = 60, ParcaUzunlugu = 120 }), NullLogger<ParcaliSesServisi>.Instance);

        var metin = string.Join(" ", Enumerable.Range(1, 12).Select(i => $"Bu {i}. cümle bağlı listeyi anlatır."));
        var d = await servis.BaslatAsync(metin, "v", 1m);
        await servis.BitmesiniBekleAsync(d.Anahtar);
        var son = servis.Durum(d.Anahtar)!;

        son.TumuHazir.Should().BeTrue();
        son.Parcalar.Should().HaveCountGreaterThan(1);
        foreach (var p in son.Parcalar)
        {
            var z = servis.Zamanlama(d.Anahtar, p.Sira)!;
            z.Should().NotBeNull();
            string.Join(" ", z.Cumleler.Select(c => c.Cumle)).Should().Be(p.Metin);
            depo.Dosyalar.Keys.Should().Contain(servis.ZamanlamaDepoAnahtari(d.Anahtar, p.Sira));
        }
    }

    [Fact]
    public void ZamanlamaJsonu_MobilAdlariyla()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(CumleZamanlayici.Tahmin("Bir. İki.", 1000));
        json.Should().Contain("\"sentences\"").And.Contain("\"startMs\"").And.Contain("\"endMs\"").And.Contain("\"estimated\":true");
    }
}
