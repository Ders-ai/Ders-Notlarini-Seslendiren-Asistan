using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.YapayZeka.Hafta7.Kota;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta7.Tests;

public class KotaTests
{
    private sealed class ElleZaman : TimeProvider
    {
        public DateTimeOffset Simdi { get; set; } = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Simdi;
    }

    private static KotaSayaci Sayac(ElleZaman? z = null, string? dosya = null, long azure = 1000, long groq = 10) => new(
        new KotaOptions
        {
            AzureKarakter = new KotaTanimi { Sinir = azure, Donem = KotaDonemi.Aylik },
            GroqIstek = new KotaTanimi { Sinir = groq, Donem = KotaDonemi.Gunluk },
            DosyaYolu = dosya
        }, NullLogger<KotaSayaci>.Instance, z ?? new ElleZaman());

    [Fact]
    public void DurdurmaOraninaGelinceYetersizDer()
    {
        var k = Sayac();
        k.YeterliMi(KotaSayaci.Azure, 900).Should().BeTrue();
        k.Ekle(KotaSayaci.Azure, 900);
        k.YeterliMi(KotaSayaci.Azure, 80).Should().BeTrue();   // 980 = %98
        k.YeterliMi(KotaSayaci.Azure, 81).Should().BeFalse();
    }

    [Fact]
    public void DonemDegisinceSifirlanir()
    {
        var z = new ElleZaman();
        var k = Sayac(z);
        k.Ekle(KotaSayaci.Groq, 10);
        k.DoluIsaretle(KotaSayaci.Azure);
        k.YeterliMi(KotaSayaci.Groq, 1).Should().BeFalse();

        z.Simdi = z.Simdi.AddDays(1);              // Groq günlük: sıfırlanır
        k.YeterliMi(KotaSayaci.Groq, 1).Should().BeTrue();
        k.YeterliMi(KotaSayaci.Azure, 1).Should().BeFalse(); // Azure aylık: hâlâ dolu

        z.Simdi = new DateTimeOffset(2027, 1, 1, 0, 0, 1, TimeSpan.Zero);
        k.YeterliMi(KotaSayaci.Azure, 1).Should().BeTrue();
    }

    [Fact]
    public void Sayaclar_DosyadanGeriYuklenir()
    {
        var dosya = Path.Combine(Path.GetTempPath(), $"kota_{Guid.NewGuid():N}.json");
        try
        {
            var z = new ElleZaman();
            Sayac(z, dosya).Ekle(KotaSayaci.Azure, 500);
            Sayac(z, dosya).Durumlar().Single(d => d.Ad == KotaSayaci.Azure).Kullanilan.Should().Be(500);
        }
        finally { File.Delete(dosya); }
    }

    [Fact]
    public async Task KotaliTts_KotaBitmekUzereyseAzureyiCagirmadanYedegeYonlendirir()
    {
        var k = Sayac(azure: 100);
        var azure = new Mock<ITtsProvider>();
        azure.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new byte[] { 1 });
        var p = new KotaliTtsProvider(azure.Object, k);

        await p.SynthesizeAsync("<speak>" + new string('a', 60) + "</speak>", "v", 1m);
        k.Durumlar().Single(d => d.Ad == KotaSayaci.Azure).Kullanilan.Should().Be(60); // SSML etiketleri sayılmaz

        var ex = await FluentActions.Awaiting(() => p.SynthesizeAsync(new string('b', 60), "v", 1m))
            .Should().ThrowAsync<SaglayiciKullanilamazException>();
        ex.Which.KotaDoldu.Should().BeTrue();
        azure.Invocations.Should().HaveCount(1);
    }

    [Fact]
    public async Task KotaliTts_Azure429DonerseDonemBoyuncaDoluSayilir()
    {
        var k = Sayac();
        var azure = new Mock<ITtsProvider>();
        azure.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BusinessValidationException("TTS", "Ses sentezleme servisi hata verdi (Kod: TooManyRequests)."));
        await FluentActions.Awaiting(() => new KotaliTtsProvider(azure.Object, k).SynthesizeAsync("x", "v", 1m))
            .Should().ThrowAsync<BusinessValidationException>();
        k.YeterliMi(KotaSayaci.Azure, 1).Should().BeFalse();
    }

    [Fact]
    public async Task YedekliTts_KotaDolunca429BeklemedenPipereGecer()
    {
        YedekliTtsProvider.DurumuSifirla();
        var k = Sayac(azure: 10);
        k.Ekle(KotaSayaci.Azure, 10);
        var azure = new Mock<ITtsProvider>();
        var piper = new Mock<ITtsProvider>();
        piper.Setup(a => a.SynthesizeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new byte[] { 2 });
        var p = new YedekliTtsProvider(new KotaliTtsProvider(azure.Object, k), piper.Object, () => true, () => true,
            TimeSpan.FromMinutes(10), NullLogger.Instance, TimeProvider.System);

        (await p.SynthesizeAsync("merhaba", "v", 1m)).Should().Equal(2);
        azure.VerifyNoOtherCalls();
        YedekliTtsProvider.DurumuSifirla();
    }

    private sealed class SahteHalka : IHaricTutabilenSoruUretici
    {
        public int Cagri;
        public bool Kota429;
        public string Ad => "Groq";
        public Task<IReadOnlyList<QuizQuestionGeneratedDto>> UretAsync(string m, int a, IReadOnlyCollection<string>? h, CancellationToken ct)
        {
            Cagri++;
            if (Kota429) throw new SaglayiciKullanilamazException("Groq", "429", kotaDoldu: true);
            return Task.FromResult<IReadOnlyList<QuizQuestionGeneratedDto>>(Array.Empty<QuizQuestionGeneratedDto>());
        }
    }

    [Fact]
    public async Task KotaliSoru_IstekleriSayarVeSinirdaDurur()
    {
        var k = Sayac(groq: 100);
        var ic = new SahteHalka();
        var h = new KotaliSoruUretici(ic, k);
        for (int i = 0; i < 98; i++) await h.UretAsync("m", 1, null, default);
        await FluentActions.Awaiting(() => h.UretAsync("m", 1, null, default)).Should().ThrowAsync<SaglayiciKullanilamazException>();
        ic.Cagri.Should().Be(98);
    }

    [Fact]
    public async Task KotaliSoru_429GelinceGunSonunaKadarDoluSayilir()
    {
        var k = Sayac();
        var ic = new SahteHalka { Kota429 = true };
        var h = new KotaliSoruUretici(ic, k);
        await FluentActions.Awaiting(() => h.UretAsync("m", 1, null, default)).Should().ThrowAsync<SaglayiciKullanilamazException>();
        ic.Kota429 = false;
        await FluentActions.Awaiting(() => h.UretAsync("m", 1, null, default)).Should().ThrowAsync<SaglayiciKullanilamazException>();
        ic.Cagri.Should().Be(1);
    }
}
