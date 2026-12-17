using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Tests;

[Collection("TtsDurum")] // YedekliTtsProvider durumu statik; testler sırayla koşmalı
public class TtsYedekTests
{
    private sealed class ElleZaman : TimeProvider
    {
        public DateTimeOffset Simdi { get; set; } = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Simdi;
    }

    private static readonly byte[] AzureSes = { 1 };
    private static readonly byte[] PiperSes = { 2 };

    private static (YedekliTtsProvider P, Mock<ITtsProvider> Azure, Mock<ITtsProvider> Piper, ElleZaman Zaman) Kur(
        bool azureAnahtar = true, bool piperVar = true)
    {
        YedekliTtsProvider.DurumuSifirla();
        var azure = new Mock<ITtsProvider>();
        var piper = new Mock<ITtsProvider>();
        azure.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>())).ReturnsAsync(AzureSes);
        piper.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>())).ReturnsAsync(PiperSes);
        var zaman = new ElleZaman();
        var p = new YedekliTtsProvider(azure.Object, piper.Object, () => azureAnahtar, () => piperVar,
            TimeSpan.FromMinutes(10), NullLogger.Instance, zaman);
        return (p, azure, piper, zaman);
    }

    private static void AzureKotaDolsun(Mock<ITtsProvider> azure) =>
        azure.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BusinessValidationException("TTS", "Ses sentezleme servisi hata verdi (Kod: TooManyRequests)."));

    [Fact]
    public async Task AzureCalisiyorsa_PiperCagrilmaz()
    {
        var (p, _, piper, _) = Kur();
        (await p.SynthesizeAsync("<speak>Merhaba</speak>", "tr-TR-EmelNeural", 1m)).Should().Equal(AzureSes);
        piper.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task AzureKotasiDolunca_PipereGecerVeBeklemeBoyuncaAzureyiDenemez()
    {
        var (p, azure, _, zaman) = Kur();
        AzureKotaDolsun(azure);

        (await p.SynthesizeAsync("x", "v", 1m)).Should().Equal(PiperSes);
        (await p.SynthesizeAsync("y", "v", 1m)).Should().Equal(PiperSes);
        azure.Invocations.Should().HaveCount(1);

        // bekleme süresi dolunca Azure yeniden denenir
        zaman.Simdi = zaman.Simdi.AddMinutes(11);
        azure.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>())).ReturnsAsync(AzureSes);
        (await p.SynthesizeAsync("z", "v", 1m)).Should().Equal(AzureSes);
    }

    [Fact]
    public async Task AzureyeUlasilamazsa_PipereGecer()
    {
        var (p, azure, _, _) = Kur();
        azure.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("ağ yok"));
        (await p.SynthesizeAsync("x", "v", 1m)).Should().Equal(PiperSes);
    }

    [Fact]
    public async Task AzureAnahtariYoksaVePiperCalismazsa_SahteSeseDuser()
    {
        var (p, azure, piper, _) = Kur(azureAnahtar: false);
        piper.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new SaglayiciKullanilamazException("Piper", "Piper çalıştırılamadı."));
        (await p.SynthesizeAsync("x", "v", 1m)).Should().Equal(AzureSes);
        azure.Invocations.Should().HaveCount(1);
    }

    [Fact]
    public async Task AzureAnahtariYoksa_DogrudanPiperKullanilir()
    {
        var (p, azure, _, _) = Kur(azureAnahtar: false);
        (await p.SynthesizeAsync("x", "v", 1m)).Should().Equal(PiperSes);
        azure.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task PiperYoksa_AzureHatasiAynenIletilir()
    {
        var (p, azure, _, _) = Kur(piperVar: false);
        AzureKotaDolsun(azure);
        await FluentActions.Awaiting(() => p.SynthesizeAsync("x", "v", 1m)).Should().ThrowAsync<BusinessValidationException>();
    }

    [Fact]
    public async Task KullaniciIptalEderse_YedegeGecilmez()
    {
        var (p, azure, piper, _) = Kur();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        azure.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new OperationCanceledException(cts.Token));
        await FluentActions.Awaiting(() => p.SynthesizeAsync("x", "v", 1m, cts.Token)).Should().ThrowAsync<OperationCanceledException>();
        piper.VerifyNoOtherCalls();
    }

    // ------------------------------------------------ Piper

    [Theory]
    [InlineData(1.0, "1.00")]
    [InlineData(2.0, "0.50")]
    [InlineData(0.5, "2.00")]
    [InlineData(1.25, "0.80")]
    [InlineData(5.0, "0.50")] // 2.0x'e sınırlanır
    public void PiperArgumanlari_HiziLengthScaleOlarakVerir(double hiz, string beklenen)
    {
        var a = PiperTtsProvider.PiperArgumanlari("model.onnx", "cikti.wav", (decimal)hiz);
        a.Should().ContainInOrder("--model", "model.onnx", "--output_file", "cikti.wav", "--length_scale", beklenen);
    }

    [Fact]
    public void FfmpegArgumanlari_SesYuksekliginiDengeler()
    {
        var a = PiperTtsProvider.FfmpegArgumanlari("ses.wav", "ses.mp3");
        a.Should().ContainInOrder("-i", "ses.wav", "-af", "loudnorm=I=-16:TP=-1.5:LRA=11", "-codec:a", "libmp3lame");
        a[^1].Should().Be("ses.mp3");
    }

    [Fact]
    public void SsmlDuzMetneCevrilir()
    {
        var ssml = SsmlBuilder.BuildSsml("Hücre & zar <önemli>", "tr-TR-EmelNeural", 1.25m);
        SsmlMetin.DuzMetin(ssml).Should().Be("Hücre & zar <önemli>");
    }

    [Fact]
    public void SsmlDuzMetin_NoktasizSlaytaDurakEkler_NormalParagrafiDegistirmez()
    {
        var satir = "Üretim Araçlarının Verilerini Kaydetmek ve Önleyici Bakım Adımlarını Dijital İkiz ile İzlemek";
        var slayt = string.Join("\n", Enumerable.Repeat(satir, 8));
        SsmlMetin.DuzMetin(slayt).Should().Be(string.Join(". ", Enumerable.Repeat(satir, 8)));

        SsmlMetin.DuzMetin("Veri yapıları\nAnkara notlarında anlatılır.").Should().Be("Veri yapıları Ankara notlarında anlatılır.");
    }

    private sealed class SahteCalistirici : IIslemCalistirici
    {
        public List<(string Program, IReadOnlyList<string> Arg, string? Girdi)> Cagrilar { get; } = new();
        public int PiperKodu { get; set; }
        public bool FfmpegVar { get; set; }

        public async Task<IslemSonucu> CalistirAsync(string program, IReadOnlyList<string> arg, string? girdi, TimeSpan z, CancellationToken ct)
        {
            Cagrilar.Add((program, arg, girdi));
            if (program == "piper")
            {
                if (PiperKodu == 0)
                    await File.WriteAllBytesAsync(arg[arg.ToList().IndexOf("--output_file") + 1], new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' }, ct);
                return new IslemSonucu(PiperKodu, PiperKodu == 0 ? "" : "model bulunamadı");
            }
            if (!FfmpegVar) throw new System.ComponentModel.Win32Exception("ffmpeg yok");
            await File.WriteAllBytesAsync(arg[^1], new byte[] { 0xFF, 0xFB }, ct);
            return new IslemSonucu(0, "");
        }
    }

    private static PiperTtsProvider Piper(SahteCalistirici c, bool etkin = true) =>
        new(Options.Create(new PiperOptions { Enabled = etkin, ExecutablePath = "piper", ModelPath = "tr.onnx", FfmpegPath = "ffmpeg" }),
            c, NullLogger<PiperTtsProvider>.Instance);

    [Fact]
    public async Task Piper_DuzMetniGonderirVeMp3Dondurur()
    {
        var c = new SahteCalistirici { FfmpegVar = true };
        var ses = await Piper(c).SynthesizeAsync(SsmlBuilder.BuildSsml("Merhaba dünya"), "v", 1m);
        ses.Should().Equal(0xFF, 0xFB);
        c.Cagrilar[0].Girdi.Should().Be("Merhaba dünya");
    }

    [Fact]
    public async Task Piper_FfmpegYoksa_WavDondurur()
    {
        var ses = await Piper(new SahteCalistirici()).SynthesizeAsync("Merhaba", "v", 1m);
        System.Text.Encoding.ASCII.GetString(ses).Should().Be("RIFF");
    }

    [Fact]
    public async Task Piper_HataKodundaKullanilamazHatasiAtar()
    {
        await FluentActions.Awaiting(() => Piper(new SahteCalistirici { PiperKodu = 1 }).SynthesizeAsync("x", "v", 1m))
            .Should().ThrowAsync<SaglayiciKullanilamazException>();
    }

    [Fact]
    public async Task Piper_KapaliysaCalistirilmaz()
    {
        var c = new SahteCalistirici();
        await FluentActions.Awaiting(() => Piper(c, etkin: false).SynthesizeAsync("x", "v", 1m))
            .Should().ThrowAsync<SaglayiciKullanilamazException>();
        c.Cagrilar.Should().BeEmpty();
    }
}
