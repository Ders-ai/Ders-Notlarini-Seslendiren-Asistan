using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.YapayZeka.Hafta7.Kota;
using SesliAsistan.YapayZeka.Hafta7.Ses;
using SesliAsistan.YapayZeka.Hafta8.Cevrimdisi;
using SesliAsistan.YapayZeka.Hafta8.Vurgulama;

namespace SesliAsistan.YapayZeka.Hafta8.Tests;

public class CevrimdisiTests
{
    private static string Metin => string.Join(" ", Enumerable.Range(1, 12).Select(i => $"Bu {i}. cümle bağlı listeyi anlatır."));

    private static (VurgulamaliParcaliSesServisi Servis, BellekDepo Depo, TaskCompletionSource Kapi) Kur()
    {
        var kapi = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cagri = 0;
        var yedek = new Mock<ITtsProvider>();
        yedek.Setup(t => t.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .Returns(async () =>
            {
                if (Interlocked.Increment(ref cagri) > 1) await kapi.Task;
                return SesOrnekleri.Mp3(100);
            });
        var kota = new KotaSayaci(new KotaOptions(), NullLogger<KotaSayaci>.Instance, TimeProvider.System);
        var tts = new YedekliZamanlamaliTts(Mock.Of<IAzureKonusmaIstemcisi>(), () => yedek.Object, kota, () => false, NullLogger.Instance);
        var depo = new BellekDepo();
        var servis = new VurgulamaliParcaliSesServisi(tts, depo,
            Options.Create(new ParcaliSesOptions { IlkParcaUzunlugu = 60, ParcaUzunlugu = 120 }), NullLogger<ParcaliSesServisi>.Instance);
        return (servis, depo, kapi);
    }

    [Fact]
    public async Task Paket_TumParcalarHazirOlunca_BoyutOzetVeZamanlamaIcerir()
    {
        var (servis, depo, kapi) = Kur();
        var paketServisi = new IndirmePaketiServisi(servis, depo);
        var d = await servis.BaslatAsync(Metin, "v", 1m);

        (await paketServisi.OlusturAsync(d.Anahtar, "Bağlı Listeler")).Durum.Should().Be(PaketDurumu.UretimSuruyor);

        kapi.SetResult();
        await servis.BitmesiniBekleAsync(d.Anahtar);
        var sonuc = await paketServisi.OlusturAsync(d.Anahtar, "Bağlı Listeler");

        sonuc.Durum.Should().Be(PaketDurumu.Hazir);
        var p = sonuc.Paket!;
        p.Parcalar.Should().HaveCount(servis.Durum(d.Anahtar)!.Parcalar.Count);
        p.Parcalar.Should().OnlyContain(x => x.Boyut == 14400 && x.SureMs == 2400 && x.Sha256.Length == 64 && x.IcerikTuru == "audio/mpeg");
        p.Parcalar.Should().OnlyContain(x => x.Zamanlama != null && x.Zamanlama.Cumleler.Count > 0);
        p.ToplamSureMs.Should().Be(2400 * p.Parcalar.Count);
        p.Dakika.Should().BeGreaterThan(0);

        // Telefon tarafındaki doğrulama: doğru dosyalar geçer, bozulan dosya yakalanır
        IndirmePaketiServisi.Dogrula(p, i => depo.Dosyalar[p.Parcalar[i].DepoAnahtari]).Should().BeEmpty();
        IndirmePaketiServisi.Dogrula(p, i => i == 1 ? new byte[] { 1, 2, 3 } : depo.Dosyalar[p.Parcalar[i].DepoAnahtari])
            .Should().Equal(1);
        IndirmePaketiServisi.Dogrula(p, _ => null).Should().HaveCount(p.Parcalar.Count);
    }

    [Fact]
    public async Task BilinmeyenBolum_BulunamadiDoner()
        => (await new IndirmePaketiServisi(Kur().Servis, new BellekDepo()).OlusturAsync("yok", "x")).Durum.Should().Be(PaketDurumu.BolumBulunamadi);

    [Fact]
    public async Task PaketJsonu_MobilUygulamaAdlariyla()
    {
        var (servis, depo, kapi) = Kur();
        kapi.SetResult();
        var d = await servis.BaslatAsync("Kısa bir cümle. İkinci cümle.", "v", 1m);
        await servis.BitmesiniBekleAsync(d.Anahtar);
        var paket = (await new IndirmePaketiServisi(servis, depo).OlusturAsync(d.Anahtar, "Başlık")).Paket!;
        var json = JsonSerializer.Serialize(paket);
        foreach (var alan in new[] { "\"title\"", "\"sizeMb\"", "\"minutes\"", "\"parts\"", "\"sha256\"", "\"timing\"", "\"startMs\"" })
            json.Should().Contain(alan);
    }
}
