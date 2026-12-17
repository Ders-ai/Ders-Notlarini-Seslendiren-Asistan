using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Services;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Tests;

/// <summary>FG-4: Aynı özetin tekrar istenmesi ve paylaşılan özete erişim.</summary>
public class SummaryServiceTests
{
    private static SummaryService CreateService(AppDbContext db) =>
        new(
            new SummaryRepository(db),
            new DocumentRepository(db),
            new GenericRepository<DocumentSection>(db),
            new TextRankSummarizer(),
            new UnitOfWork(db),
            NullLogger<SummaryService>.Instance,
            TestHelpers.CreateSharedAccess(db));

    private const string Content =
        "Normalizasyon, ilişkisel veritabanı tasarımında veri tekrarını azaltma sürecidir. " +
        "Birinci normal form her hücrenin tek değer içermesini ister. " +
        "İkinci normal form kısmi bağımlılıkları ortadan kaldırır. " +
        "Üçüncü normal form geçişli bağımlılıkları kaldırır. " +
        "Bu kurallar güncelleme anomalilerini önler.";

    private static async Task<(User Owner, Document Doc, DocumentSection Section)> SeedAsync(AppDbContext db)
    {
        var owner = new User { Email = "ozet@uni.edu.tr", FullName = "Özet", PasswordHash = "h" };
        var doc = new Document { Title = "Veritabanı", OriginalFileName = "db.pdf", StoragePath = "p", Owner = owner };
        var section = new DocumentSection { Document = doc, Title = "Normalizasyon", Content = Content };
        await db.Users.AddAsync(owner);
        await db.DocumentSections.AddAsync(section);
        await db.SaveChangesAsync();
        return (owner, doc, section);
    }

    [Fact]
    public async Task CreateSummary_AyniBolumAyniUzunluk_YeniKayitAcmadanAyniOzetiDoner()
    {
        using var db = TestHelpers.CreateDb();
        var (owner, doc, section) = await SeedAsync(db);
        var service = CreateService(db);

        var first = await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Medium);
        var second = await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Medium);

        second.Id.Should().Be(first.Id);
        (await db.Summaries.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task GetSummary_HerkeseAcikPaylasilanOzet_BaskaKullaniciGorebilir()
    {
        using var db = TestHelpers.CreateDb();
        var (owner, doc, section) = await SeedAsync(db);
        var reader = new User { Email = "okur@uni.edu.tr", FullName = "Okur", PasswordHash = "h" };
        await db.Users.AddAsync(reader);
        await db.SaveChangesAsync();

        var service = CreateService(db);
        var created = await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Short);

        var notShared = () => service.GetSummaryAsync(reader.Id, created.Id);
        await notShared.Should().ThrowAsync<NotFoundException>();

        await db.SharedContents.AddAsync(new SharedContent
        {
            OwnerId = owner.Id, Title = "Özet", ContentType = SharedContentType.Summary,
            ContentId = created.Id, Privacy = PrivacyLevel.Public
        });
        await db.SaveChangesAsync();

        var shared = await service.GetSummaryAsync(reader.Id, created.Id);
        shared.Content.Should().Be(created.Content);
    }

    // ---- Yapay zekâ (Groq) özeti: bölüm + uzunluk + metin hash'i ile saklama ----

    /// <summary>Gerçek Groq yerine: her çağrıda farklı metin üretir (önbellek metne göre aranırsa yakalanmaz).</summary>
    private sealed class SayanOzetleyici(bool basarili = true) : IGenerativeSummarizer
    {
        public bool Basarili { get; set; } = basarili;
        public int Cagri { get; private set; }
        public Task<GeneratedSummary?> TrySummarizeAsync(string text, string? title, SummaryLength length, CancellationToken ct = default)
        {
            Cagri++;
            return Task.FromResult(Basarili ? new GeneratedSummary($"Groq özeti {Cagri}: normalizasyon veri tekrarını azaltır.", "Groq") : null);
        }
    }

    private static SummaryService CreateService(AppDbContext db, IGenerativeSummarizer generative) =>
        new(
            new SummaryRepository(db),
            new DocumentRepository(db),
            new GenericRepository<DocumentSection>(db),
            new TextRankSummarizer(),
            new UnitOfWork(db),
            NullLogger<SummaryService>.Instance,
            TestHelpers.CreateSharedAccess(db),
            generativeSummarizer: generative);

    [Fact]
    public async Task GroqOzeti_IkinciIstekteGroqaGidilmez_KayitHashIleSaklanir()
    {
        using var db = TestHelpers.CreateDb();
        var (owner, doc, section) = await SeedAsync(db);
        var groq = new SayanOzetleyici();
        var service = CreateService(db, groq);

        var first = await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Medium);
        var second = await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Medium);

        groq.Cagri.Should().Be(1);
        second.Id.Should().Be(first.Id);
        second.Content.Should().Be(first.Content).And.StartWith("Groq özeti 1");
        second.SectionId.Should().Be(section.Id);
        var kayit = await db.Summaries.SingleAsync();
        kayit.SectionId.Should().Be(section.Id);
        kayit.Source.Should().Be("Groq");
        kayit.SourceHash.Should().Be(SummaryService.ContentHash(Content)).And.HaveLength(64);

        // Farklı uzunluk ayrı özettir
        await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Short);
        groq.Cagri.Should().Be(2);
    }

    [Fact]
    public async Task GroqOzeti_BolumMetniDegisirse_YenidenUretilir()
    {
        using var db = TestHelpers.CreateDb();
        var (owner, doc, section) = await SeedAsync(db);
        var groq = new SayanOzetleyici();
        var service = CreateService(db, groq);

        await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Medium);
        section.Content += " Dördüncü normal form çok değerli bağımlılıkları ele alır.";
        await db.SaveChangesAsync();
        await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Medium);

        groq.Cagri.Should().Be(2);
    }

    [Fact]
    public async Task GroqKullanilamazsa_TextRankOzetiDoner_OnbellekSayilmaz_SonrakiIstekteGroqYenidenDenenir()
    {
        using var db = TestHelpers.CreateDb();
        var (owner, doc, section) = await SeedAsync(db);
        var groq = new SayanOzetleyici(basarili: false);
        var service = CreateService(db, groq);

        var yedek = await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Medium);
        yedek.Content.Should().Be(new TextRankSummarizer().Summarize(Content, SummaryLength.Medium));
        var yedekKayit = await db.Summaries.SingleAsync();
        yedekKayit.Source.Should().Be(SummaryService.TextRankSource);
        yedekKayit.SourceHash.Should().BeNull("TextRank yedeği yapay zekâ önbelleği sayılmaz");

        // Groq düzeldi: aynı bölüm ve uzunluk için yeniden denenir
        groq.Basarili = true;
        var groqOzeti = await service.CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Medium);
        groq.Cagri.Should().Be(2);
        groqOzeti.Id.Should().NotBe(yedek.Id);
        groqOzeti.Content.Should().StartWith("Groq özeti 2");
    }

    [Fact]
    public async Task AyniAndaGelenIkiIstek_GroqaBirKezGider()
    {
        var dbAdi = Guid.NewGuid().ToString();
        AppDbContext Ac() => new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(dbAdi).Options);
        using var db = Ac();
        var (owner, doc, section) = await SeedAsync(db);
        var groq = new YavasSayanOzetleyici();

        using var db1 = Ac();
        using var db2 = Ac();
        var a = CreateService(db1, groq).CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Detailed);
        var b = CreateService(db2, groq).CreateSummaryAsync(owner.Id, doc.Id, section.Id, SummaryLength.Detailed);
        var sonuc = await Task.WhenAll(a, b);

        groq.Cagri.Should().Be(1);
        sonuc[1].Id.Should().Be(sonuc[0].Id);
    }

    private sealed class YavasSayanOzetleyici : IGenerativeSummarizer
    {
        private int _cagri;
        public int Cagri => _cagri;
        public async Task<GeneratedSummary?> TrySummarizeAsync(string text, string? title, SummaryLength length, CancellationToken ct = default)
        {
            var n = Interlocked.Increment(ref _cagri);
            await Task.Delay(100, ct);
            return new GeneratedSummary($"Groq özeti {n}.", "Groq");
        }
    }
}
