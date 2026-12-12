using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Services;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Tests;

/// <summary>
/// Hafta 7: parçalı ses (ilk parçanın hemen hazır olması), düşük güvenli bilgi kartları ve
/// test hazır bildirimi.
/// </summary>
public class Hafta7Tests
{
    internal static async Task<(User User, Document Doc, DocumentSection Section)> SeedAsync(AppDbContext db, string content)
    {
        var user = new User { Email = "h7@uni.edu.tr", FullName = "Hafta Yedi", PasswordHash = "h" };
        var doc = new Document { Title = "Ders", OriginalFileName = "d.pdf", StoragePath = "p", Owner = user };
        var section = new DocumentSection { Document = doc, Title = "Bölüm", Content = content };
        await db.Users.AddAsync(user);
        await db.DocumentSections.AddAsync(section);
        await db.SaveChangesAsync();
        return (user, doc, section);
    }

    internal static string LongText(int sentences) => string.Join(" ", Enumerable.Range(1, sentences)
        .Select(i => $"Bu bölümdeki {i:D4} numaralı cümle örnek bir açıklama içermektedir."));

    // ---- Parçalı ses ----

    [Fact]
    public async Task AudioParts_UzunBolum_IlkParcaHemenHazirKalanlarKuyruga()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await SeedAsync(db, LongText(200));
        var queue = new AudioPartQueue();
        var sut = TestHelpers.CreateTtsService(db, partQueue: queue);

        var result = await sut.GetSectionAudioPartsAsync(user.Id, doc.Id, section.Id, null, null);

        result.TotalParts.Should().BeGreaterThan(1);
        result.IsComplete.Should().BeFalse();
        result.ReadyParts.Should().Be(1);
        result.Parts[0].IsReady.Should().BeTrue();
        result.Parts[0].Url.Should().StartWith($"/api/v1/audio/{result.Parts[0].AudioId}?expires=");
        result.Parts.Skip(1).Should().OnlyContain(p => !p.IsReady && p.Url == null);

        // Kalan her parça kuyrukta ve "üretiliyor" olarak işaretli; ikinci sorgu kuyruğa tekrar eklemez
        var jobs = new List<AudioPartJob>();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        await foreach (var job in queue.DequeueAllAsync(cts.Token))
        {
            jobs.Add(job);
            if (jobs.Count == result.TotalParts - 1) break;
        }
        jobs.Should().OnlyContain(j => queue.IsInProgress(j.Key));
        (await queue.EnqueueAsync(jobs[0])).Should().BeFalse();
    }

    [Fact]
    public async Task AudioParts_ArkaPlandaUretilenParcalar_SonrakiSorgudaHazirDoner()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await SeedAsync(db, LongText(120));
        var queue = new AudioPartQueue();
        var sut = TestHelpers.CreateTtsService(db, partQueue: queue);

        var first = await sut.GetSectionAudioPartsAsync(user.Id, doc.Id, section.Id, null, null);

        // Arka plan işleyicisinin yaptığı adım
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        var processed = 0;
        await foreach (var job in queue.DequeueAllAsync(cts.Token))
        {
            await sut.SynthesizeTextAudioAsync(job.DocumentId, job.Text, job.Voice, job.Speed);
            queue.Complete(job.Key);
            if (++processed == first.TotalParts - 1) break;
        }

        var second = await sut.GetSectionAudioPartsAsync(user.Id, doc.Id, section.Id, null, null);
        second.IsComplete.Should().BeTrue();
        second.ReadyParts.Should().Be(first.TotalParts);
        second.Parts.Select(p => p.Index).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task AudioParts_BolumunTamamiOnbellekte_TekParcaHazirDoner()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await SeedAsync(db, "Kısa bir bölüm metnidir.");
        var sut = TestHelpers.CreateTtsService(db, partQueue: new AudioPartQueue());
        var whole = await sut.SynthesizeSectionAudioAsync(user.Id, doc.Id, section.Id, null, null);

        var parts = await sut.GetSectionAudioPartsAsync(user.Id, doc.Id, section.Id, null, null);

        parts.IsComplete.Should().BeTrue();
        parts.Parts.Should().ContainSingle().Which.AudioId.Should().Be(whole.AudioId);
    }

    [Fact]
    public async Task AudioParts_BaskaKullanicininBelgesi_NotFound()
    {
        using var db = TestHelpers.CreateDb();
        var (_, doc, section) = await SeedAsync(db, "Metin.");
        var sut = TestHelpers.CreateTtsService(db, partQueue: new AudioPartQueue());

        var act = () => sut.GetSectionAudioPartsAsync(Guid.NewGuid(), doc.Id, section.Id, null, null);

        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task AudioParts_IlkParcaBaskaIstekteUretiliyorsa_IkinciKezSentezlenmez()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await SeedAsync(db, LongText(120));
        var queue = new AudioPartQueue();
        var sut = TestHelpers.CreateTtsService(db, partQueue: queue);
        var firstChunk = TextChunker.SplitIntoChunks(section.Content.Trim())[0].Trim();
        queue.TryBegin(TtsService.PartKey(firstChunk, TestHelpers.Tts.DefaultVoice, TestHelpers.Tts.DefaultSpeed)).Should().BeTrue();

        var result = await sut.GetSectionAudioPartsAsync(user.Id, doc.Id, section.Id, null, null);

        result.Parts[0].IsReady.Should().BeFalse();
        (await db.AudioAssets.CountAsync()).Should().Be(0);
    }

    // ---- Düşük güvenli bilgi kartları ----

    [Fact]
    public void DefinitionMatcher_KalipVarsaYuksekGuvenYoksaDusukGuven()
    {
        var matcher = new DefinitionMatcher();
        const string text = "Normalizasyon veri tekrarını azaltma sürecidir. Denormalizasyon bazı sorgularda performans için kullanılır.";

        matcher.Match("Normalizasyon", text)!.FromPattern.Should().BeTrue();
        matcher.Match("Denormalizasyon", text)!.FromPattern.Should().BeFalse();
        matcher.FindDefinition("Denormalizasyon", text).Should().Contain("performans");
    }

    internal static FlashcardService CreateFlashcardService(AppDbContext db) =>
        new(new FlashcardDeckRepository(db),
            new GenericRepository<Flashcard>(db),
            new DocumentRepository(db),
            new GenericRepository<DocumentSection>(db),
            new KeyTermExtractor(),
            new DefinitionMatcher(),
            TestHelpers.CreateTtsService(db),
            new UnitOfWork(db),
            NullLogger<FlashcardService>.Instance,
            corrections: new GenericRepository<FlashcardCorrection>(db));

    [Fact]
    public async Task UpdateCard_KullaniciDuzeltince_DuzenlemenizOnerilirEtiketiKalkar()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, _) = await SeedAsync(db, "Metin.");
        var deck = new FlashcardDeck { Document = doc, Owner = user, Title = "Deste" };
        var card = new Flashcard { Deck = deck, Front = "Kavram", Back = "Kavramın geçtiği cümle.", NeedsReview = true };
        await db.FlashcardDecks.AddAsync(deck);
        await db.Flashcards.AddAsync(card);
        await db.SaveChangesAsync();
        var service = CreateFlashcardService(db);

        (await service.GetDeckAsync(user.Id, deck.Id)).Cards.Single().NeedsReview.Should().BeTrue();

        var updated = await service.UpdateCardAsync(user.Id, card.Id, new UpdateFlashcardRequest("Kavram", "Düzeltilmiş tanım."));

        updated.NeedsReview.Should().BeFalse();
        (await db.Flashcards.SingleAsync()).NeedsReview.Should().BeFalse();
    }

    // ---- Test hazır bildirimi ----

    [Fact]
    public async Task GenerateQuestions_TestHazirOlunca_SahibineTestEkraninaYonlendirenBildirimGider()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await SeedAsync(db,
            "Birincil anahtar her satırı tekil olarak tanımlar. Yabancı anahtar tablolar arası ilişki kurar.");
        var service = new QuizService(
            new QuizRepository(db),
            new GenericRepository<QuizQuestion>(db),
            new QuizAttemptRepository(db),
            new DocumentRepository(db),
            new GenericRepository<DocumentSection>(db),
            new MockQuizGenerator(),
            new UnitOfWork(db),
            NullLogger<QuizService>.Instance,
            notifications: NotificationServiceTests.CreateService(db));

        var quiz = await service.CreateQuizAsync(user.Id, doc.Id, new CreateQuizRequest(section.Id, 2));

        var notification = await db.Notifications.SingleAsync();
        notification.UserId.Should().Be(user.Id);
        notification.Type.Should().Be(NotificationType.QuizReady);
        notification.TargetId.Should().Be(quiz.Id);
        notification.Title.Should().Be("Testin Hazır");
    }
}
