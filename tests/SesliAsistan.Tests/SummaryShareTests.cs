using FluentAssertions;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;
using Xunit;

namespace SesliAsistan.Tests;

/// <summary>Sesli özetin paylaşılması: içerik kimliği özetin kendisidir, başlık bölüm adından oluşur.</summary>
public class SummaryShareTests
{
    [Fact]
    public async Task OzetPaylasimi_BolumAdiVeUzunlukla_Basliklanir()
    {
        using var db = TestHelpers.CreateDb();
        var user = new User { Email = "dilara@uni.edu.tr", FullName = "Dilara", PasswordHash = "h" };
        var doc = new Document { Title = "Proje Raporu", OriginalFileName = "r.pdf", StoragePath = "p", Owner = user };
        var section = new DocumentSection { Document = doc, Title = "3.1. Takım Üyeleri Tanımı", Level = 2, OrderIndex = 0, Content = "Metin." };
        var summary = new Summary { Document = doc, Owner = user, Length = SummaryLength.Medium, Content = "Özet metni.", SectionId = section.Id };
        db.AddRange(user, doc, section, summary);
        await db.SaveChangesAsync();

        var share = await SocialImprovementsTests.CreateShareService(db)
            .CreateShareAsync(user.Id, new ShareContentRequest(SharedContentType.Summary, summary.Id, PrivacyLevel.Friends));

        share.Title.Should().Be("3.1. Takım Üyeleri Tanımı · Orta özet");
    }

    [Fact]
    public async Task OzetPaylasimi_BolumBilinmiyorsa_BelgeAdiniKullanir()
    {
        using var db = TestHelpers.CreateDb();
        var user = new User { Email = "dilara@uni.edu.tr", FullName = "Dilara", PasswordHash = "h" };
        var doc = new Document { Title = "Proje Raporu", OriginalFileName = "r.pdf", StoragePath = "p", Owner = user };
        var summary = new Summary { Document = doc, Owner = user, Length = SummaryLength.Short, Content = "Özet." };
        db.AddRange(user, doc, summary);
        await db.SaveChangesAsync();

        var share = await SocialImprovementsTests.CreateShareService(db)
            .CreateShareAsync(user.Id, new ShareContentRequest(SharedContentType.Summary, summary.Id, PrivacyLevel.Friends));

        share.Title.Should().Be("Proje Raporu · Kısa özet");
    }

    [Fact]
    public async Task OzetYerineBolumKimligiGonderilirse_OzetBulunamadi()
    {
        // Mobilin eski hatası: özet yerine bölüm kimliği gönderiliyordu.
        using var db = TestHelpers.CreateDb();
        var user = new User { Email = "dilara@uni.edu.tr", FullName = "Dilara", PasswordHash = "h" };
        var doc = new Document { Title = "Proje Raporu", OriginalFileName = "r.pdf", StoragePath = "p", Owner = user };
        var section = new DocumentSection { Document = doc, Title = "3.1", Level = 1, OrderIndex = 0, Content = "Metin." };
        db.AddRange(user, doc, section);
        await db.SaveChangesAsync();

        var act = () => SocialImprovementsTests.CreateShareService(db)
            .CreateShareAsync(user.Id, new ShareContentRequest(SharedContentType.Summary, section.Id, PrivacyLevel.Friends));

        await act.Should().ThrowAsync<NotFoundException>().WithMessage("Paylaşılacak özet bulunamadı.");
    }
}
