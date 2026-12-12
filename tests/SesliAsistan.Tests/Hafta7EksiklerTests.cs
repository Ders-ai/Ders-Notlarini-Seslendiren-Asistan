using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SesliAsistan.Business.DTOs.Auth;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Services;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Tests;

/// <summary>
/// Hafta 6-7 raporlarıyla karşılaştırmada bulunan eksikler: akışta içerik sayısı, düzeltilen kartların saklanması
/// ve çıkışta cihaz kaydının silinmesi.
/// </summary>
public class Hafta7EksiklerTests
{
    // ---- Akışta içerik sayısı ----

    [Fact]
    public async Task GetFeed_DesteKartSayisiTestSoruSayisiOzetSifirDoner()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, _) = await Hafta7Tests.SeedAsync(db, "Metin.");
        var deck = new FlashcardDeck { Document = doc, Owner = user, Title = "Deste" };
        for (var i = 0; i < 3; i++)
            deck.Cards.Add(new Flashcard { Front = $"K{i}", Back = $"T{i}", OrderIndex = i });
        var quiz = new Quiz { Document = doc, Owner = user, Title = "Test", Status = QuizStatus.Ready };
        for (var i = 0; i < 2; i++)
            quiz.Questions.Add(new QuizQuestion { QuestionText = $"S{i}", OrderIndex = i });
        await db.FlashcardDecks.AddAsync(deck);
        await db.Quizzes.AddAsync(quiz);
        var now = DateTime.UtcNow;
        await db.SharedContents.AddRangeAsync(
            new SharedContent { Owner = user, Title = "Deste", ContentType = SharedContentType.FlashcardDeck, ContentId = deck.Id, Privacy = PrivacyLevel.Public, CreatedAt = now },
            new SharedContent { Owner = user, Title = "Test", ContentType = SharedContentType.Quiz, ContentId = quiz.Id, Privacy = PrivacyLevel.Public, CreatedAt = now.AddSeconds(1) },
            new SharedContent { Owner = user, Title = "Özet", ContentType = SharedContentType.Summary, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Public, CreatedAt = now.AddSeconds(2) });
        await db.SaveChangesAsync();

        var feed = new FeedService(new SharedContentRepository(db), new FriendshipRepository(db), new StudyGroupRepository(db));
        var result = await feed.GetFeedAsync(user.Id, null, 10);

        result.Items.Single(i => i.ContentType == SharedContentType.FlashcardDeck).ItemCount.Should().Be(3);
        result.Items.Single(i => i.ContentType == SharedContentType.Quiz).ItemCount.Should().Be(2);
        result.Items.Single(i => i.ContentType == SharedContentType.Summary).ItemCount.Should().Be(0);
    }

    // ---- Düzeltilen kartların saklanması ----

    private static async Task<(User User, Flashcard Card)> SeedCardAsync(SesliAsistan.DataAccess.Context.AppDbContext db, bool needsReview)
    {
        var (user, doc, _) = await Hafta7Tests.SeedAsync(db, "Metin.");
        var deck = new FlashcardDeck { Document = doc, Owner = user, Title = "Deste" };
        var card = new Flashcard { Deck = deck, Front = "Kavram", Back = "Kavramın geçtiği cümle.", NeedsReview = needsReview };
        await db.FlashcardDecks.AddAsync(deck);
        await db.Flashcards.AddAsync(card);
        await db.SaveChangesAsync();
        return (user, card);
    }

    [Fact]
    public async Task UpdateCard_KartDegisince_EskiVeYeniHaliSaklanir()
    {
        using var db = TestHelpers.CreateDb();
        var (user, card) = await SeedCardAsync(db, needsReview: true);
        var service = Hafta7Tests.CreateFlashcardService(db);

        await service.UpdateCardAsync(user.Id, card.Id, new UpdateFlashcardRequest("Kavram", "  Düzeltilmiş tanım.  "));

        var correction = await db.FlashcardCorrections.SingleAsync();
        correction.FlashcardId.Should().Be(card.Id);
        correction.UserId.Should().Be(user.Id);
        correction.OldFront.Should().Be("Kavram");
        correction.OldBack.Should().Be("Kavramın geçtiği cümle.");
        correction.NewFront.Should().Be("Kavram");
        correction.NewBack.Should().Be("Düzeltilmiş tanım.");
        correction.WasFlagged.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateCard_IcerikAyniysa_DuzeltmeKaydiAcilmaz()
    {
        using var db = TestHelpers.CreateDb();
        var (user, card) = await SeedCardAsync(db, needsReview: true);
        var service = Hafta7Tests.CreateFlashcardService(db);

        var updated = await service.UpdateCardAsync(user.Id, card.Id, new UpdateFlashcardRequest("Kavram", "Kavramın geçtiği cümle."));

        updated.NeedsReview.Should().BeFalse();
        (await db.FlashcardCorrections.CountAsync()).Should().Be(0);
    }

    // ---- Çıkışta cihaz kaydının silinmesi ----

    private static readonly RegisterRequest Register = new("cikis@firat.edu.tr", "Guclu1234", "Çıkış Testi");

    [Fact]
    public async Task Logout_CihazAnahtariVerilirse_CihazKaydiSilinir()
    {
        using var db = TestHelpers.CreateDb();
        var auth = TestHelpers.CreateAuthService(db);
        var session = await auth.RegisterAsync(Register, null);
        await db.DeviceTokens.AddAsync(new DeviceToken { UserId = session.User.Id, Token = "ExponentPushToken[cikis]", Platform = "android" });
        await db.SaveChangesAsync();

        await auth.LogoutAsync(session.RefreshToken, "ExponentPushToken[cikis]");

        (await db.DeviceTokens.CountAsync()).Should().Be(0);
        (await db.RefreshTokens.SingleAsync()).RevokedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Logout_CihazAnahtariYoksa_CihazKaydiKalir()
    {
        using var db = TestHelpers.CreateDb();
        var auth = TestHelpers.CreateAuthService(db);
        var session = await auth.RegisterAsync(Register, null);
        await db.DeviceTokens.AddAsync(new DeviceToken { UserId = session.User.Id, Token = "ExponentPushToken[kalir]", Platform = "android" });
        await db.SaveChangesAsync();

        await auth.LogoutAsync(session.RefreshToken);

        (await db.DeviceTokens.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task Logout_BaskaKullanicininCihazAnahtari_Silinmez()
    {
        using var db = TestHelpers.CreateDb();
        var auth = TestHelpers.CreateAuthService(db);
        var session = await auth.RegisterAsync(Register, null);
        var other = new User { Email = "diger@firat.edu.tr", FullName = "Diğer", PasswordHash = "h" };
        await db.Users.AddAsync(other);
        await db.DeviceTokens.AddAsync(new DeviceToken { User = other, Token = "ExponentPushToken[diger]", Platform = "android" });
        await db.SaveChangesAsync();

        await auth.LogoutAsync(session.RefreshToken, "ExponentPushToken[diger]");

        (await db.DeviceTokens.SingleAsync()).UserId.Should().Be(other.Id);
    }
}
