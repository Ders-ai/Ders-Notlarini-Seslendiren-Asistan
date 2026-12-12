using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Hafta9.Kartlar;

namespace SesliAsistan.Tests;

/// <summary>
/// Hafta 9: Kaynak kısıtlı bilgi kartı üretimi (istem mühendisliği). Testler uygulamanın gerçek servis kayıtlarıyla
/// (API → yapay zekâ modülü) çalışır; yalnızca dil modeli sahte modelle değiştirilir.
/// </summary>
public class FlashcardGenerationServiceTests
{
    private const string Metin =
        "Normalizasyon, ilişkisel veritabanında veri tekrarını azaltma sürecidir. " +
        "Birincil anahtar her satırı tekil olarak tanımlar. " +
        "Yabancı anahtar iki tablo arasında ilişki kurar.";

    private static object Kart(string front, string back, string? quote) => new { front, back, quote };

    private static async Task<(IReadOnlyList<SesliAsistan.Business.DTOs.Learning.FlashcardDto> Kartlar, SahteModel Model)> UretAsync(
        params object[] modelKartlari)
    {
        var model = new SahteModel(JsonSerializer.Serialize(new { cards = modelKartlari }));
        using var sp = YapayZekaEntegrasyonTests.ApiServisleri(s =>
        {
            s.RemoveAll<IKartModeli>();
            s.AddSingleton<IKartModeli>(model);
        });
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (user, doc, section) = await Hafta7Tests.SeedAsync(db, Metin);

        var deck = await scope.ServiceProvider.GetRequiredService<IFlashcardService>()
            .CreateFromSectionAsync(user.Id, doc.Id, section.Id, null);
        return (deck.Cards, model);
    }

    [Fact]
    public async Task GecerliKart_KaynakAlintisiylaDesteyeGirer()
    {
        var (kartlar, model) = await UretAsync(
            Kart("Normalizasyon nedir?", "Veri tekrarını azaltma süreci.", "Normalizasyon, ilişkisel veritabanında veri tekrarını azaltma sürecidir."));

        var kart = kartlar.Should().ContainSingle().Subject;
        kart.Front.Should().Be("Normalizasyon nedir?");
        kart.Back.Should().Contain("Kaynak: “Normalizasyon, ilişkisel veritabanında veri tekrarını azaltma sürecidir.”");
        kart.NeedsReview.Should().BeFalse();
        model.SistemIstemi.Should().Contain("Yalnızca verilen bölüm metninden üret, dış bilgi ekleme");
        model.KullaniciIstemi.Should().Contain(Metin);
    }

    [Fact]
    public async Task DisBilgiIcerenKart_Elenir()
    {
        var (kartlar, _) = await UretAsync(
            Kart("Normalizasyonu kim buldu?", "Edgar Codd 1970 yılında IBM'de geliştirdi.", "Normalizasyon, ilişkisel veritabanında veri tekrarını azaltma sürecidir."),
            Kart("Birincil anahtar", "Her satırı tekil olarak tanımlar.", "Birincil anahtar her satırı tekil olarak tanımlar."));

        kartlar.Select(k => k.Front).Should().Equal("Birincil anahtar");
    }

    [Fact]
    public async Task OnYuzu12KelimedenUzunKart_Elenir()
    {
        var (kartlar, _) = await UretAsync(
            Kart("İlişkisel veritabanında iki tablo arasında ilişki kurmak için kullanılan anahtarın adı ve görevi nedir acaba?",
                "Yabancı anahtar iki tablo arasında ilişki kurar.", "Yabancı anahtar iki tablo arasında ilişki kurar."),
            Kart("Yabancı anahtar", "İki tablo arasında ilişki kurar.", "Yabancı anahtar iki tablo arasında ilişki kurar."));

        kartlar.Select(k => k.Front).Should().Equal("Yabancı anahtar");
    }

    [Fact]
    public async Task AlintisiOlmayanVeyaMetindeGecmeyenKartlar_ElenirVeKuralTabanliKartlaraDonulur()
    {
        var (kartlar, _) = await UretAsync(
            Kart("Birincil anahtar", "Her satırı tekil olarak tanımlar.", null),
            Kart("Yabancı anahtar", "İki tablo arasında ilişki kurar.", "Yabancı anahtar tabloları birbirine bağlayan sütundur."));

        // GenAI kartlarının hiçbiri doğrulamadan geçmediği için kural tabanlı kartlar üretilir (kaynak satırı olmaz)
        kartlar.Should().NotBeEmpty();
        kartlar.Should().OnlyContain(k => !k.Back.Contains("Kaynak:"));
    }

    [Fact]
    public async Task GecersizBolumKimligi_IstekReddedilir()
    {
        var model = new SahteModel("{\"cards\":[]}");
        using var sp = YapayZekaEntegrasyonTests.ApiServisleri(s => { s.RemoveAll<IKartModeli>(); s.AddSingleton<IKartModeli>(model); });
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (user, doc, _) = await Hafta7Tests.SeedAsync(db, Metin);

        await FluentActions.Awaiting(() => scope.ServiceProvider.GetRequiredService<IFlashcardService>()
                .CreateFromSectionAsync(user.Id, doc.Id, Guid.NewGuid(), null))
            .Should().ThrowAsync<NotFoundException>();
        model.Cagri.Should().Be(0);
    }

    private sealed class SahteModel(string cevap) : IKartModeli
    {
        public string Ad => "Sahte";
        public int Cagri { get; private set; }
        public string SistemIstemi { get; private set; } = "";
        public string KullaniciIstemi { get; private set; } = "";

        public Task<string?> TamamlaAsync(string sistemIstemi, string kullaniciIstemi, CancellationToken ct = default)
        {
            Cagri++;
            SistemIstemi = sistemIstemi;
            KullaniciIstemi = kullaniciIstemi;
            return Task.FromResult<string?>(cevap);
        }
    }
}

/// <summary>
/// Hafta 9: Pozisyon ağırlıklı kısa özet. Uygulamanın kayıtlı özetleyicisi (API → yapay zekâ modülü) Yunus'un beş
/// örnek ders metniyle sınanır.
/// </summary>
public class SummarizationServiceTests
{
    private static IEnumerable<string> OrnekMetinler()
    {
        var kok = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(YapayZekaEntegrasyonTests.AyarDosyasi())))!;
        return Directory.GetFiles(Path.Combine(kok, "yapay-zeka-modulu", "hafta9", "ornek-metinler"), "*.txt")
            .OrderBy(f => f)
            .Select(File.ReadAllText);
    }

    private static List<string> Cumleler(string metin) =>
        TextChunker.SplitIntoSentences(metin).Select(c => c.Trim()).Where(c => c.Length > 0).ToList();

    /// <summary>Paragrafların ilk ve son cümleleri.</summary>
    private static HashSet<string> ParagrafSinirlari(string metin) =>
        metin.Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Select(Cumleler)
            .Where(c => c.Count > 0)
            .SelectMany(c => new[] { c[0], c[^1] })
            .ToHashSet();

    private static ITitleAwareSummarizer Ozetleyici(ServiceProvider sp) => sp.GetRequiredService<ITitleAwareSummarizer>();

    [Fact]
    public void KisaOzet_ParagrafBasiVeSonuCumleleriniDuzTextRankKadarYaDaDahaCokSecer()
    {
        using var sp = YapayZekaEntegrasyonTests.ApiServisleri();
        int agirlikli = 0, duz = 0;
        foreach (var metin in OrnekMetinler())
        {
            var sinirlar = ParagrafSinirlari(metin);
            agirlikli += Cumleler(Ozetleyici(sp).Summarize(metin, null, SummaryLength.Short)).Count(sinirlar.Contains);
            duz += Cumleler(new TextRankSummarizer().Summarize(metin, SummaryLength.Short)).Count(sinirlar.Contains);
        }

        agirlikli.Should().BeGreaterThanOrEqualTo(duz);
        agirlikli.Should().BeGreaterThan(0);
    }

    [Fact]
    public void KisaOrtaDetayli_TutarlidirVeYalnizcaMetindekiCumlelerdenOlusur()
    {
        using var sp = YapayZekaEntegrasyonTests.ApiServisleri();
        foreach (var metin in OrnekMetinler())
        {
            var kaynak = Cumleler(metin).ToHashSet();
            var kisa = Cumleler(Ozetleyici(sp).Summarize(metin, null, SummaryLength.Short));
            var orta = Cumleler(Ozetleyici(sp).Summarize(metin, null, SummaryLength.Medium));
            var detayli = Cumleler(Ozetleyici(sp).Summarize(metin, null, SummaryLength.Detailed));

            kisa.Should().NotBeEmpty();
            kisa.Count.Should().BeLessThanOrEqualTo(orta.Count);
            orta.Count.Should().BeLessThanOrEqualTo(detayli.Count);
            kisa.Concat(orta).Concat(detayli).Should().OnlyContain(c => kaynak.Contains(c));
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\n  ")]
    public void BosMetin_HataVermedenBosOzetDoner(string metin)
    {
        using var sp = YapayZekaEntegrasyonTests.ApiServisleri();

        Ozetleyici(sp).Summarize(metin, "Başlık", SummaryLength.Short).Should().BeNullOrWhiteSpace();
    }
}
