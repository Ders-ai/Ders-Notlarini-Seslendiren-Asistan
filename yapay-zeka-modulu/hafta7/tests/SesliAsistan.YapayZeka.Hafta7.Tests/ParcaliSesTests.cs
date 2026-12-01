using System.Collections.Concurrent;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.YapayZeka.Hafta7.Ses;

namespace SesliAsistan.YapayZeka.Hafta7.Tests;

public class ParcaliSesTests
{
    private sealed class BellekDepo : IFileStorage
    {
        public ConcurrentDictionary<string, byte[]> Dosyalar { get; } = new();
        public async Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default)
        {
            using var ms = new MemoryStream();
            await content.CopyToAsync(ms, ct);
            var k = $"{folder}/{Guid.NewGuid():N}{extension}";
            Dosyalar[k] = ms.ToArray();
            return k;
        }
        public Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default) => Task.FromResult<Stream>(new MemoryStream(Dosyalar[storageKey]));
        public Task DeleteAsync(string storageKey, CancellationToken ct = default) { Dosyalar.TryRemove(storageKey, out _); return Task.CompletedTask; }
    }

    /// <summary>İlk parça hemen, diğerleri bir kapı açılana kadar bekleyen sahte TTS.</summary>
    private sealed class KapiliTts : ITtsProvider
    {
        public TaskCompletionSource Kapi { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Cagri;
        public Func<int, bool> HataVer { get; set; } = _ => false;
        public async Task<byte[]> SynthesizeAsync(string ssml, string voice, decimal speed, CancellationToken ct = default)
        {
            var n = Interlocked.Increment(ref Cagri);
            if (n > 1) await Kapi.Task.WaitAsync(ct);
            if (HataVer(n)) throw new HttpRequestException("ağ hatası");
            return new byte[] { 0xFF, 0xFB, (byte)n };
        }
    }

    private static string UzunMetin(int cumle) =>
        string.Join(" ", Enumerable.Range(1, cumle).Select(i => $"Bu bölümdeki {i}. cümle veri yapılarını anlatan uzunca bir açıklamadır."));

    private static ParcaliSesServisi Servis(ITtsProvider tts, IFileStorage depo, int yeniden = 2) =>
        new(tts, depo, Options.Create(new ParcaliSesOptions { IlkParcaUzunlugu = 200, ParcaUzunlugu = 600, YenidenDeneme = yeniden }),
            NullLogger<ParcaliSesServisi>.Instance);

    [Fact]
    public void Parcala_IlkParcaKisaDigerleriUzun_MetinKaybolmaz()
    {
        var metin = UzunMetin(40);
        var p = ParcaliSesServisi.Parcala(metin, 200, 600);
        p.Count.Should().BeGreaterThan(2);
        p[0].Length.Should().BeLessThanOrEqualTo(200);
        p.Skip(1).Should().OnlyContain(x => x.Length <= 600);
        string.Join(" ", p).Replace(" ", "").Should().Be(metin.Replace(" ", ""));
    }

    [Fact]
    public void Parcala_TekUzunCumle_SinirAsilmaz()
    {
        var metin = string.Join(" ", Enumerable.Repeat("kelime", 300)) + ".";
        ParcaliSesServisi.Parcala(metin, 200, 600).Should().OnlyContain(x => x.Length <= 600);
    }

    [Fact]
    public async Task IlkParca_DigerleriBeklenmedenHazirDoner()
    {
        var tts = new KapiliTts();
        var depo = new BellekDepo();
        var s = Servis(tts, depo);

        var durum = await s.BaslatAsync(UzunMetin(40), "tr-TR-EmelNeural", 1m);

        durum.IlkParcaHazir.Should().BeTrue();
        durum.TumuHazir.Should().BeFalse();
        durum.Parcalar[0].DepoAnahtari.Should().EndWith(".mp3");

        tts.Kapi.SetResult();
        await s.BitmesiniBekleAsync(durum.Anahtar);
        s.Durum(durum.Anahtar)!.TumuHazir.Should().BeTrue();
        depo.Dosyalar.Should().HaveCount(durum.Parcalar.Count);
    }

    [Fact]
    public async Task AyniBolumIkinciKez_YenidenUretmez()
    {
        var tts = new KapiliTts();
        tts.Kapi.SetResult();
        var s = Servis(tts, new BellekDepo());
        var ilk = await s.BaslatAsync(UzunMetin(10), "v", 1m);
        await s.BitmesiniBekleAsync(ilk.Anahtar);
        var cagri = tts.Cagri;

        var ikinci = await s.BaslatAsync(UzunMetin(10), "v", 1m);
        ikinci.TumuHazir.Should().BeTrue();
        tts.Cagri.Should().Be(cagri);
        (await s.BaslatAsync(UzunMetin(10), "v", 1.5m)).Anahtar.Should().NotBe(ilk.Anahtar);
    }

    [Fact]
    public async Task HataliParca_OtomatikYenidenDenenir()
    {
        var tts = new KapiliTts { HataVer = n => n == 2 }; // 2. çağrı (parça 1'in ilk denemesi) hata verir
        tts.Kapi.SetResult();
        var s = Servis(tts, new BellekDepo());
        var d = await s.BaslatAsync(UzunMetin(20), "v", 1m);
        await s.BitmesiniBekleAsync(d.Anahtar);
        var son = s.Durum(d.Anahtar)!;
        son.TumuHazir.Should().BeTrue();
        son.Parcalar[1].Deneme.Should().Be(2);
    }

    [Fact]
    public async Task SurekliHataVerenParca_HataOlurVeElleYenidenDenenebilir()
    {
        var bozuk = true;
        var tts = new KapiliTts { HataVer = n => n > 1 && bozuk };
        tts.Kapi.SetResult();
        var s = Servis(tts, new BellekDepo(), yeniden: 1);
        var d = await s.BaslatAsync(UzunMetin(20), "v", 1m);
        await s.BitmesiniBekleAsync(d.Anahtar);
        s.Durum(d.Anahtar)!.HataVar.Should().BeTrue();
        s.Durum(d.Anahtar)!.IlkParcaHazir.Should().BeTrue();

        bozuk = false;
        s.YenidenDene(d.Anahtar);
        await s.BitmesiniBekleAsync(d.Anahtar);
        s.Durum(d.Anahtar)!.TumuHazir.Should().BeTrue();
    }

    [Fact]
    public async Task Iptal_KaydiKilitliBirakmaz()
    {
        var tts = new KapiliTts();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var s = Servis(new IptalEdenTts(), new BellekDepo());
        await FluentActions.Awaiting(() => s.BaslatAsync("Bir cümle.", "v", 1m, cts.Token)).Should().ThrowAsync<OperationCanceledException>();
        (await Servis(tts, new BellekDepo()).BaslatAsync("Bir cümle.", "v", 1m)).IlkParcaHazir.Should().BeTrue();
        s.Durum(ParcaliSesServisi.AnahtarUret("Bir cümle.", "v", 1m)).Should().BeNull();
    }

    private sealed class IptalEdenTts : ITtsProvider
    {
        public Task<byte[]> SynthesizeAsync(string ssml, string voice, decimal speed, CancellationToken ct = default)
        {
            ct.ThrowIfCancellationRequested();
            return Task.FromResult(Array.Empty<byte>());
        }
    }

    [Fact]
    public void PiperWavCiktisi_WavUzantisiAlir()
    {
        ParcaliSesServisi.SesUzantisi("RIFF...."u8.ToArray()).Should().Be(".wav");
        ParcaliSesServisi.SesUzantisi(new byte[] { 0xFF, 0xFB }).Should().Be(".mp3");
    }
}
