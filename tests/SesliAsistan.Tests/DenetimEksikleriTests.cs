using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SesliAsistan.API.Controllers;
using SesliAsistan.API.Extensions;
using SesliAsistan.API.YapayZeka;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Services;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;

namespace SesliAsistan.Tests;

/// <summary>
/// Raporlarla kod karşılaştırmasında bulunan eksikler: elle kart ekleme/silme, "Testlerim" listesi ve kota,
/// yönetim paneli sorguları, "Paylaşımlarım" ve profil sayaçları, düzeltme deposu, şikâyet erişim kontrolü.
/// </summary>
public class DenetimEksikleriTests
{
    // ---- Elle kart ekleme ve silme (5. hafta) ----

    private static FlashcardService KartServisi(AppDbContext db, IFlashcardCorrectionSink? sink = null) =>
        new(new FlashcardDeckRepository(db), new GenericRepository<Flashcard>(db), new DocumentRepository(db),
            new GenericRepository<DocumentSection>(db), new KeyTermExtractor(), new DefinitionMatcher(),
            TestHelpers.CreateTtsService(db), new UnitOfWork(db), NullLogger<FlashcardService>.Instance,
            corrections: new GenericRepository<FlashcardCorrection>(db), correctionSink: sink);

    [Fact]
    public async Task AddCard_KartDesteninSonunaEklenir()
    {
        using var db = TestHelpers.CreateDb();
        var user = ReviewServiceTests.AddUser(db, "a@test");
        var (deck, _) = ReviewServiceTests.AddDeck(db, user, 2);

        var card = await KartServisi(db).AddCardAsync(user.Id, deck.Id, new CreateFlashcardRequest("  Yeni kavram ", " Tanımı. "));

        card.Front.Should().Be("Yeni kavram");
        card.Back.Should().Be("Tanımı.");
        card.OrderIndex.Should().Be(2);
        card.NeedsReview.Should().BeFalse();
        (await db.Flashcards.CountAsync(c => c.DeckId == deck.Id)).Should().Be(3);
    }

    [Fact]
    public async Task AddCard_BosYuzVeBaskasininDestesi_Reddedilir()
    {
        using var db = TestHelpers.CreateDb();
        var owner = ReviewServiceTests.AddUser(db, "a@test");
        var other = ReviewServiceTests.AddUser(db, "b@test");
        var (deck, _) = ReviewServiceTests.AddDeck(db, owner, 1);
        var sut = KartServisi(db);

        await FluentActions.Awaiting(() => sut.AddCardAsync(owner.Id, deck.Id, new CreateFlashcardRequest(" ", "Arka")))
            .Should().ThrowAsync<BusinessValidationException>();
        await FluentActions.Awaiting(() => sut.AddCardAsync(other.Id, deck.Id, new CreateFlashcardRequest("Ön", "Arka")))
            .Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task DeleteCard_SahibiSiler_BaskasiSilemez()
    {
        using var db = TestHelpers.CreateDb();
        var owner = ReviewServiceTests.AddUser(db, "a@test");
        var other = ReviewServiceTests.AddUser(db, "b@test");
        var (_, cards) = ReviewServiceTests.AddDeck(db, owner, 2);
        var sut = KartServisi(db);

        await FluentActions.Awaiting(() => sut.DeleteCardAsync(other.Id, cards[0].Id)).Should().ThrowAsync<NotFoundException>();
        await sut.DeleteCardAsync(owner.Id, cards[0].Id);

        (await db.Flashcards.Select(c => c.Id).ToListAsync()).Should().Equal(cards[1].Id);
    }

    [Fact]
    public async Task DesteListesi_KartSayilariDogruVeKartlarYuklenmez()
    {
        using var db = TestHelpers.CreateDb();
        var user = ReviewServiceTests.AddUser(db, "a@test");
        ReviewServiceTests.AddDeck(db, user, 3);
        ReviewServiceTests.AddDeck(db, user, 5);
        db.ChangeTracker.Clear();

        var decks = await KartServisi(db).GetUserDecksAsync(user.Id);

        decks.Select(d => d.CardCount).Should().BeEquivalentTo([3, 5]);
        db.ChangeTracker.Entries<Flashcard>().Should().BeEmpty();
    }

    // ---- Düzeltmelerin yapay zekâ modülünün deposuna yazılması (Yunus, Hafta 7) ----

    [Fact]
    public async Task UpdateCard_TanimDegisince_DuzeltmeDeposunaYazilir_HataGuncellemeyiBozmaz()
    {
        using var db = TestHelpers.CreateDb();
        var user = ReviewServiceTests.AddUser(db, "a@test");
        var (_, cards) = ReviewServiceTests.AddDeck(db, user, 2);
        cards[0].NeedsReview = true;
        await db.SaveChangesAsync();
        var dosya = Path.Combine(Path.GetTempPath(), $"duzeltme-{Guid.NewGuid():N}.jsonl");
        var depo = new JsonlKartDuzeltmeDeposu(dosya);
        var sut = KartServisi(db, new KartDuzeltmeDeposuAdaptoru(depo, TimeProvider.System));

        await sut.UpdateCardAsync(user.Id, cards[0].Id, new UpdateFlashcardRequest("Kavram 0", "Düzeltilmiş tanım."));
        await sut.UpdateCardAsync(user.Id, cards[1].Id, new UpdateFlashcardRequest("Yeni ön yüz", "Tanım 1")); // tanım aynı

        var kayit = (await depo.TumuAsync()).Should().ContainSingle().Subject;
        (kayit.Terim, kayit.EskiTanim, kayit.YeniTanim, kayit.EskiKaynak)
            .Should().Be(("Kavram 0", "Tanım 0", "Düzeltilmiş tanım.", TanimKaynagi.TerimCumlesi));

        var bozuk = KartServisi(db, new HataVerenDepo());
        var sonuc = await bozuk.UpdateCardAsync(user.Id, cards[1].Id, new UpdateFlashcardRequest("Yeni ön yüz", "Başka tanım."));
        sonuc.Back.Should().Be("Başka tanım.");
        File.Delete(dosya);
    }

    private sealed class HataVerenDepo : IFlashcardCorrectionSink
    {
        public Task RecordAsync(string term, string oldDefinition, string newDefinition, bool wasFlagged, CancellationToken ct = default) =>
            throw new IOException("Disk dolu");
    }

    // ---- "Testlerim" listesi ve günlük kota (5. hafta) ----

    private static QuizService TestServisi(AppDbContext db, int? gunlukSinir = null) =>
        new(new QuizRepository(db), new GenericRepository<QuizQuestion>(db), new QuizAttemptRepository(db),
            new DocumentRepository(db), new GenericRepository<DocumentSection>(db), new MockQuizGenerator(),
            new UnitOfWork(db), NullLogger<QuizService>.Instance,
            groqOptions: gunlukSinir is null ? null : Options.Create(new GroqOptions { MaxDailyQuizzesPerUser = gunlukSinir.Value }));

    private static (User User, Quiz Quiz, QuizQuestion Q1, QuizQuestion Q2) TestKur(AppDbContext db)
    {
        var user = new User { Email = "q@test", FullName = "Q", PasswordHash = "h" };
        var doc = new Document { Title = "Veritabanı Notları", OriginalFileName = "d.pdf", StoragePath = "p", Owner = user };
        var quiz = new Quiz { Document = doc, Owner = user, Title = "Normalizasyon", Status = QuizStatus.Ready };
        var q1 = new QuizQuestion { Quiz = quiz, QuestionText = "S1", OptionsJson = "[\"A\",\"B\",\"C\",\"D\"]", CorrectOptionIndex = 1, OrderIndex = 0 };
        var q2 = new QuizQuestion { Quiz = quiz, QuestionText = "S2", OptionsJson = "[\"A\",\"B\",\"C\",\"D\"]", CorrectOptionIndex = 2, OrderIndex = 1 };
        quiz.Questions.Add(q1);
        quiz.Questions.Add(q2);
        db.Quizzes.Add(quiz);
        db.SaveChanges();
        return (user, quiz, q1, q2);
    }

    [Fact]
    public async Task Testlerim_SonPuanVeDenemeSayisiyla_Listelenir()
    {
        using var db = TestHelpers.CreateDb();
        var (user, quiz, q1, q2) = TestKur(db);
        var sut = TestServisi(db);
        await sut.SubmitAttemptAsync(user.Id, quiz.Id, new SubmitQuizAttemptRequest([new(q1.Id, 0), new(q2.Id, 0)]));
        await Task.Delay(5);
        await sut.SubmitAttemptAsync(user.Id, quiz.Id, new SubmitQuizAttemptRequest([new(q1.Id, 1), new(q2.Id, 0)]));

        var liste = await sut.GetUserQuizzesAsync(user.Id);

        var t = liste.Should().ContainSingle().Subject;
        (t.Title, t.Subject, t.QuestionCount, t.Status, t.LastScore, t.Attempts)
            .Should().Be(("Normalizasyon", "Veritabanı Notları", 2, QuizStatus.Ready, (int?)50, 2));
        (await sut.GetUserQuizzesAsync(Guid.NewGuid())).Should().BeEmpty();
    }

    [Fact]
    public async Task GunlukKota_AyardanOkunur_KalanDogruHesaplanir()
    {
        using var db = TestHelpers.CreateDb();
        var (user, quiz, _, _) = TestKur(db); // bugün 1 test üretilmiş

        var kota = await TestServisi(db, gunlukSinir: 3).GetQuotaAsync(user.Id);

        kota.Should().Be(new QuizQuotaDto(1, 3, 2));
        (await TestServisi(db).GetQuotaAsync(user.Id)).Limit.Should().Be(QuizService.MaxDailyQuizzesPerUser);
    }

    // ---- 7. hafta raporundaki regresyon testleri ----

    [Fact]
    public async Task Puanlama_SaltOkunurdur_SorularDegismez_AyniSoruIkiKezGelseHataVermez()
    {
        using var db = TestHelpers.CreateDb();
        var (user, quiz, q1, q2) = TestKur(db);
        db.ChangeTracker.Clear();

        var sonuc = await TestServisi(db).SubmitAttemptAsync(user.Id, quiz.Id,
            new SubmitQuizAttemptRequest([new(q1.Id, 0), new(q1.Id, 1), new(q2.Id, 2)]));

        sonuc.Score.Should().Be(100); // aynı soru için son cevap geçerli
        db.ChangeTracker.Entries<QuizQuestion>().Should().BeEmpty();
        db.ChangeTracker.Entries<Quiz>().Should().BeEmpty();
        (await db.QuizAttempts.CountAsync()).Should().Be(1);
    }

    [Fact]
    public void IstekSiniri_GirisYapanKullaniciyaGore_DigerleriIpyeGoreBolunur()
    {
        var giris = new DefaultHttpContext();
        var id = Guid.NewGuid();
        giris.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, id.ToString())], "jwt"));
        giris.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.5");
        var anonim = new DefaultHttpContext();
        anonim.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.5");

        // Aynı kampüs Wi-Fi'ından (aynı IP) gelen iki öğrenci birbirinin kotasını tüketmez
        ServiceCollectionExtensions.GetRateLimitPartitionKey(giris).Should().Be($"user:{id}");
        ServiceCollectionExtensions.GetRateLimitPartitionKey(anonim).Should().Be("ip:10.0.0.5");
    }

    [Fact]
    public async Task SesDosyasi_AkisOlarakVeRangeDestegiyleGonderilir()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await Hafta7Tests.SeedAsync(db, "Kısa bir bölüm metni.");
        var tts = TestHelpers.CreateTtsService(db);
        var audio = await tts.SynthesizeSectionAudioAsync(user.Id, doc.Id, section.Id, null, null);
        var signer = new AudioUrlSigner(Options.Create(TestHelpers.Jwt));
        var q = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri("http://x" + audio.Url).Query);
        var controller = new AudioController(tts, signer, new LocalFileStorage(Options.Create(new FileStorageOptions())));

        var sonuc = await controller.StreamAudio(audio.AudioId, long.Parse(q["expires"]!), q["sig"], CancellationToken.None);

        var dosya = sonuc.Should().BeOfType<FileStreamResult>().Subject;
        dosya.EnableRangeProcessing.Should().BeTrue();
        dosya.FileStream.Length.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task HataliSesParcasi_SonrakiSorguda_YenidenKuyrugaAlinir()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await Hafta7Tests.SeedAsync(db, Hafta7Tests.LongText(200));
        var queue = new AudioPartQueue();
        var sut = TestHelpers.CreateTtsService(db, partQueue: queue);

        var ilk = await sut.GetSectionAudioPartsAsync(user.Id, doc.Id, section.Id, null, null);
        var isler = new List<AudioPartJob>();
        using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2)))
            await foreach (var job in queue.DequeueAllAsync(cts.Token))
            {
                isler.Add(job);
                if (isler.Count == ilk.TotalParts - 1) break;
            }
        // Arka plan işleyicisi parçaları üretemedi: hata sonrası yalnızca "üretiliyor" işareti kaldırılır
        foreach (var job in isler) queue.Complete(job.Key);

        var ikinci = await sut.GetSectionAudioPartsAsync(user.Id, doc.Id, section.Id, null, null);

        ikinci.ReadyParts.Should().Be(1);
        isler.Should().OnlyContain(j => queue.IsInProgress(j.Key), "hatalı parçalar yeniden üretilmek üzere kuyruğa alınır");
    }

    // ---- Yönetim paneli sorguları (6. hafta, FG-8) ----

    [Fact]
    public async Task Yonetim_KullaniciListesi_SayaclarVeArama()
    {
        using var db = TestHelpers.CreateDb();
        var ali = new User { Email = "ali@firat.edu.tr", FullName = "Ali Kaya", PasswordHash = "h", IsSuspended = true, SuspensionExpiresAt = DateTime.UtcNow.AddDays(3) };
        var ayse = new User { Email = "ayse@firat.edu.tr", FullName = "Ayşe Demir", PasswordHash = "h" };
        db.Users.AddRange(ali, ayse);
        db.Documents.Add(new Document { Title = "D", OriginalFileName = "d.pdf", StoragePath = "p", Owner = ali });
        var s1 = new SharedContent { Owner = ali, Title = "Deste", ContentType = SharedContentType.FlashcardDeck, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Public };
        var s2 = new SharedContent { Owner = ali, Title = "Kaldırılan", ContentType = SharedContentType.Quiz, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Public, IsRemoved = true };
        db.SharedContents.AddRange(s1, s2);
        db.ContentReports.Add(new ContentReport { Reporter = ayse, SharedContent = s1, Reason = "Spam" });
        await db.SaveChangesAsync();
        var sut = new AdminQueryService(new UserRepository(db), new GenericRepository<Document>(db),
            new GenericRepository<SharedContent>(db), new GenericRepository<ContentReport>(db), new AdminActionRepository(db));

        var aranan = await sut.GetUsersAsync("kaya", 1, 20);
        var hepsi = await sut.GetUsersAsync(null, 1, 20);

        var a = aranan.Items.Should().ContainSingle().Subject;
        (a.Documents, a.Shares, a.RemovedContents, a.Reports, a.Suspended).Should().Be((1, 2, 1, 1, true));
        a.Role.Should().Be("Student"); // mobil ve giriş yanıtıyla aynı biçim
        hepsi.TotalCount.Should().Be(2);
        (await sut.GetUserAsync(ayse.Id)).Suspended.Should().BeFalse();
        await FluentActions.Awaiting(() => sut.GetUserAsync(Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task Yonetim_DenetimKaydi_EnYeniOnceVeHedefAdiyla()
    {
        using var db = TestHelpers.CreateDb();
        var admin = new User { Email = "admin@test", FullName = "Yönetici", PasswordHash = "h", Role = UserRole.Admin };
        var ogrenci = new User { Email = "o@test", FullName = "Öğrenci Bir", PasswordHash = "h" };
        var share = new SharedContent { Owner = ogrenci, Title = "Uygunsuz özet", ContentType = SharedContentType.Summary, ContentId = Guid.NewGuid() };
        db.AddRange(admin, ogrenci, share);
        await db.SaveChangesAsync();
        db.AdminActions.Add(new AdminAction { AdminId = admin.Id, ActionType = AdminActionType.RemoveContent, TargetType = "SharedContent", TargetId = share.Id, Reason = "Telif", CreatedAt = DateTime.UtcNow.AddMinutes(-5) });
        await db.SaveChangesAsync();
        await Task.Delay(5);
        db.AdminActions.Add(new AdminAction { AdminId = admin.Id, ActionType = AdminActionType.SuspendUser, TargetType = "User", TargetId = ogrenci.Id });
        await db.SaveChangesAsync();
        var sut = new AdminQueryService(new UserRepository(db), new GenericRepository<Document>(db),
            new GenericRepository<SharedContent>(db), new GenericRepository<ContentReport>(db), new AdminActionRepository(db));

        var kayit = await sut.GetAuditAsync(50);

        kayit.Select(k => (k.Title, k.Detail, k.Admin)).Should().Equal(
            ("Kullanıcı askıya alındı", "Öğrenci Bir", "Yönetici"),
            ("İçerik kaldırıldı", "Uygunsuz özet", "Yönetici"));
    }

    // ---- Paylaşımlarım, profil sayaçları ve paylaşımı geri alma (6. hafta) ----

    [Fact]
    public async Task Paylasimlarim_ProfilSayaclari_VePaylasimiGeriAlma()
    {
        using var db = TestHelpers.CreateDb();
        var ben = ReviewServiceTests.AddUser(db, "ben@test");
        var arkadas = ReviewServiceTests.AddUser(db, "arkadas@test");
        var grup = new StudyGroup { Name = "Veritabanı", InviteCode = "ABC123", OwnerId = ben.Id };
        db.StudyGroups.Add(grup);
        db.GroupMembers.Add(new GroupMember { Group = grup, UserId = ben.Id, Role = GroupRole.Owner });
        db.Friendships.Add(new Friendship { RequesterId = ben.Id, AddresseeId = arkadas.Id, Status = FriendshipStatus.Accepted });
        var acik = new SharedContent { OwnerId = ben.Id, Title = "Deste", ContentType = SharedContentType.FlashcardDeck, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Group, Group = grup };
        var kaldirilan = new SharedContent { OwnerId = ben.Id, Title = "Kaldırılan", ContentType = SharedContentType.Quiz, ContentId = Guid.NewGuid(), IsRemoved = true };
        db.SharedContents.AddRange(acik, kaldirilan);
        await db.SaveChangesAsync();
        var profil = new ProfileQueryService(new GenericRepository<SharedContent>(db), new GenericRepository<Friendship>(db), new GenericRepository<GroupMember>(db));
        var paylasim = SocialImprovementsTests.CreateShareService(db);

        var benimkiler = await profil.GetMySharesAsync(ben.Id);
        benimkiler.Should().HaveCount(2);
        benimkiler.Single(s => s.ShareId == acik.Id).GroupName.Should().Be("Veritabanı");
        (await profil.GetStatsAsync(ben.Id)).Should().Be(new ProfileStatsDto(1, 1, 1));

        await FluentActions.Awaiting(() => paylasim.DeleteShareAsync(arkadas.Id, acik.Id)).Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => paylasim.DeleteShareAsync(ben.Id, kaldirilan.Id)).Should().ThrowAsync<BusinessValidationException>();
        await paylasim.DeleteShareAsync(ben.Id, acik.Id);
        (await profil.GetMySharesAsync(ben.Id)).Select(s => s.ShareId).Should().Equal(kaldirilan.Id);
    }

    // ---- Şikâyet erişim kontrolü (6. hafta) ----

    [Fact]
    public async Task Sikayet_GorulemeyenIcerik_404_GorulebilenIcerikKaydedilir()
    {
        using var db = TestHelpers.CreateDb();
        var sahip = ReviewServiceTests.AddUser(db, "sahip@test");
        var yabanci = ReviewServiceTests.AddUser(db, "yabanci@test");
        var ozel = new SharedContent { OwnerId = sahip.Id, Title = "Özel", ContentType = SharedContentType.Summary, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Private };
        var herkese = new SharedContent { OwnerId = sahip.Id, Title = "Açık", ContentType = SharedContentType.Summary, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Public };
        db.SharedContents.AddRange(ozel, herkese);
        await db.SaveChangesAsync();
        var sut = new ModerationService(new ContentReportRepository(db), new SharedContentRepository(db), new UserRepository(db),
            new RefreshTokenRepository(db), new AdminActionRepository(db), new DocumentRepository(db), new AudioAssetRepository(db),
            new QuizRepository(db), new UnitOfWork(db), NullLogger<ModerationService>.Instance,
            shareAccess: new ShareAccessHandler(new UserRepository(db), new FriendshipRepository(db), new StudyGroupRepository(db)));

        await FluentActions.Awaiting(() => sut.ReportContentAsync(yabanci.Id, new CreateReportRequest(ozel.Id, "Spam")))
            .Should().ThrowAsync<NotFoundException>();
        await sut.ReportContentAsync(yabanci.Id, new CreateReportRequest(herkese.Id, "Spam"));

        (await db.ContentReports.Select(r => r.SharedContentId).ToListAsync()).Should().Equal(herkese.Id);
    }
}

public class KaydetmeKurallariTests
{
    [Fact]
    public void SenkronKaydetme_DeZamanDamgasiVeYumusakSilmeUygular()
    {
        using var db = TestHelpers.CreateDb();
        var user = new User { Email = "s@test", FullName = "S", PasswordHash = "h" };
        db.Users.Add(user);
        db.SaveChanges();
        user.CreatedAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));

        db.Users.Remove(user);
        db.SaveChanges();

        db.Users.IgnoreQueryFilters().Single(u => u.Id == user.Id).IsDeleted.Should().BeTrue();
    }
}

public class MobilSozlesmeTests
{
    /// <summary>Yönetim paneli kullanıcı satırının JSON'u mobilin AdminUser tipiyle aynı alan adlarını ve rol biçimini kullanır.</summary>
    [Fact]
    public void AdminUserDto_JsonBicimi_MobilleAyni()
    {
        var dto = new AdminUserDto(Guid.NewGuid(), "Ali", "ali@test", UserRole.Admin.ToString(), false, null, 0, 1, 2, 0, DateTime.UtcNow, null);
        var json = System.Text.Json.JsonSerializer.Serialize(dto, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

        json.Should().Contain("\"role\":\"Admin\"");
        foreach (var alan in new[] { "id", "fullName", "suspended", "suspendedUntil", "reports", "documents", "shares", "removedContents", "createdAt" })
            json.Should().Contain($"\"{alan}\":");
    }
}
