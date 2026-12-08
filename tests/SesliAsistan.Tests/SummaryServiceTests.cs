using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SesliAsistan.Business.Exceptions;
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
}
