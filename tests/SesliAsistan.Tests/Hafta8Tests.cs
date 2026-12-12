using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Learning;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Services;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Tests;

/// <summary>Hafta 8: Leitner kutu sistemiyle aralıklı tekrar ve günlük tekrar hatırlatması.</summary>
public class LeitnerSchedulerTests
{
    private static readonly DateTime Now = new(2026, 11, 25, 10, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(1, 2, 2)]
    [InlineData(2, 3, 4)]
    [InlineData(3, 4, 8)]
    [InlineData(4, 5, 16)]
    public void DogruCevap_KartiBirUstKutuyaTasirVeAraligiIkiKatinaCikarir(int box, int expectedBox, int expectedDays)
    {
        var o = LeitnerScheduler.Review(box, correct: true, Now);

        o.PreviousBox.Should().Be(box);
        o.NewBox.Should().Be(expectedBox);
        o.IntervalDays.Should().Be(expectedDays);
        o.NextDueAt.Should().Be(Now.AddDays(expectedDays));
        o.Lapsed.Should().BeFalse();
    }

    [Fact]
    public void BesinciKutudakiKart_DogruCevaptaBesinciKutudaKalir()
    {
        var o = LeitnerScheduler.Review(5, correct: true, Now);

        o.NewBox.Should().Be(5);
        o.IntervalDays.Should().Be(16);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(3, true)]
    [InlineData(5, true)]
    public void YanlisCevap_KartiBirinciKutuyaDondururVeErtesiGunSorar(int box, bool expectedLapse)
    {
        var o = LeitnerScheduler.Review(box, correct: false, Now);

        o.NewBox.Should().Be(1);
        o.NextDueAt.Should().Be(Now.AddDays(1));
        o.Lapsed.Should().Be(expectedLapse);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(9, 5)]
    public void GecersizKutuNumarasi_1Ile5ArasinaCekilir(int box, int expectedPrevious) =>
        LeitnerScheduler.Review(box, correct: true, Now).PreviousBox.Should().Be(expectedPrevious);

    [Theory]
    [InlineData(10, 16, 6)]   // bugün 16:00'dan önce → bugün
    [InlineData(17, 16, 23)]  // 16:00 geçti → yarın
    [InlineData(16, 16, 24)]  // tam saatinde → yarın (aynı gün iki kez gönderilmez)
    public void Hatirlatma_BirSonrakiAyarlananSaatteCalisir(int nowHour, int runHour, int expectedHours) =>
        LeitnerScheduler.DelayUntilNextRun(Now.Date.AddHours(nowHour), runHour).Should().Be(TimeSpan.FromHours(expectedHours));
}

public class ReviewServiceTests
{
    private readonly AppDbContext _db = TestHelpers.CreateDb();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero));
    private readonly ReviewService _sut;

    public ReviewServiceTests()
    {
        _sut = new ReviewService(new FlashcardDeckRepository(_db), new GenericRepository<Flashcard>(_db),
            new FlashcardReviewRepository(_db), new UnitOfWork(_db), _clock);
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    internal static User AddUser(AppDbContext db, string email)
    {
        var user = new User { Email = email, FullName = email, PasswordHash = "h" };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }

    internal static (FlashcardDeck Deck, List<Flashcard> Cards) AddDeck(AppDbContext db, User owner, int cardCount)
    {
        var doc = new Document { Title = "Ders", OriginalFileName = "d.pdf", StoragePath = "p", OwnerId = owner.Id };
        var deck = new FlashcardDeck { Document = doc, OwnerId = owner.Id, Title = "Deste" };
        var cards = Enumerable.Range(0, cardCount)
            .Select(i => new Flashcard { Deck = deck, Front = $"Kavram {i}", Back = $"Tanım {i}", OrderIndex = i })
            .ToList();
        db.FlashcardDecks.Add(deck);
        db.Flashcards.AddRange(cards);
        db.SaveChanges();
        return (deck, cards);
    }

    [Fact]
    public async Task HicTekrarEdilmemisKartlar_YeniOlarakListelenir()
    {
        var user = AddUser(_db, "a@test");
        var (_, cards) = AddDeck(_db, user, 3);

        var due = await _sut.GetDueCardsAsync(user.Id, null, 20);

        due.Select(c => c.CardId).Should().Equal(cards.Select(c => c.Id));
        due.Should().OnlyContain(c => c.IsNew && c.Box == 1 && c.DueAt == null);
    }

    [Fact]
    public async Task DogruBilinenKart_TekrarGununeKadarListedenCikar_SonraGeriGelir()
    {
        var user = AddUser(_db, "a@test");
        var (_, cards) = AddDeck(_db, user, 1);

        var review = await _sut.SubmitAsync(user.Id, cards[0].Id, new SubmitReviewRequest(true));

        review.Should().Be(new ReviewResultDto(cards[0].Id, 1, 2, Now.AddDays(2), 2));
        (await _sut.GetDueCardsAsync(user.Id, null, 20)).Should().BeEmpty();

        _clock.Advance(TimeSpan.FromDays(2));
        var due = (await _sut.GetDueCardsAsync(user.Id, null, 20)).Should().ContainSingle().Subject;
        due.IsNew.Should().BeFalse();
        due.Box.Should().Be(2);
    }

    [Fact]
    public async Task UstKutudakiKart_YanlisCevaplanincaBirinciKutuyaDonerVeUnutmaSayilir()
    {
        var user = AddUser(_db, "a@test");
        var (_, cards) = AddDeck(_db, user, 1);
        await _sut.SubmitAsync(user.Id, cards[0].Id, new SubmitReviewRequest(true));
        await _sut.SubmitAsync(user.Id, cards[0].Id, new SubmitReviewRequest(true));

        var result = await _sut.SubmitAsync(user.Id, cards[0].Id, new SubmitReviewRequest(false));

        result.PreviousBox.Should().Be(3);
        result.NewBox.Should().Be(1);
        var state = await _db.FlashcardReviewStates.SingleAsync();
        (state.ReviewCount, state.CorrectCount, state.LapseCount).Should().Be((3, 2, 1));
        state.LastReviewedAt.Should().Be(Now);
    }

    [Fact]
    public async Task ZamaniGecmisKartlar_YeniKartlardanOnceGelir()
    {
        var user = AddUser(_db, "a@test");
        var (_, cards) = AddDeck(_db, user, 3);
        // 3. kart daha önce yanlış cevaplanmış ve tekrar günü gelmiş olsun
        _db.FlashcardReviewStates.Add(new FlashcardReviewState { UserId = user.Id, FlashcardId = cards[2].Id, Box = 1, DueAt = Now.AddHours(-3) });
        await _db.SaveChangesAsync();

        var due = await _sut.GetDueCardsAsync(user.Id, null, 20);

        due.Select(c => c.CardId).Should().Equal(cards[2].Id, cards[0].Id, cards[1].Id);
        due[0].IsNew.Should().BeFalse();
    }

    [Fact]
    public async Task IlerlemeKullaniciyaOzeldir_BaskaKullanicininKartinaErisilemez()
    {
        var owner = AddUser(_db, "a@test");
        var other = AddUser(_db, "b@test");
        var (deck, cards) = AddDeck(_db, owner, 2);

        await FluentActions.Awaiting(() => _sut.SubmitAsync(other.Id, cards[0].Id, new SubmitReviewRequest(true)))
            .Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => _sut.GetDeckStatsAsync(other.Id, deck.Id)).Should().ThrowAsync<NotFoundException>();
        await FluentActions.Awaiting(() => _sut.GetDueCardsAsync(other.Id, deck.Id, 20)).Should().ThrowAsync<NotFoundException>();
        (await _sut.GetDueCardsAsync(other.Id, null, 20)).Should().BeEmpty();
        (await _db.FlashcardReviewStates.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task DesteOzeti_KutuDagiliminiVeOgrenilenOraniDogruHesaplar()
    {
        var user = AddUser(_db, "a@test");
        var (deck, cards) = AddDeck(_db, user, 4);
        _db.FlashcardReviewStates.AddRange(
            new FlashcardReviewState { UserId = user.Id, FlashcardId = cards[0].Id, Box = 5, DueAt = Now.AddDays(10) },
            new FlashcardReviewState { UserId = user.Id, FlashcardId = cards[1].Id, Box = 2, DueAt = Now.AddDays(-1) },
            new FlashcardReviewState { UserId = user.Id, FlashcardId = cards[2].Id, Box = 2, DueAt = Now.AddDays(1) });
        await _db.SaveChangesAsync();

        var stats = await _sut.GetDeckStatsAsync(user.Id, deck.Id);

        stats.TotalCards.Should().Be(4);
        stats.NewCards.Should().Be(1);
        stats.DueNow.Should().Be(2); // 1 gecikmiş + 1 yeni
        stats.BoxCounts.Should().Equal(0, 2, 0, 0, 1);
        stats.MasteredPercent.Should().Be(25.0);
        stats.NextDueAt.Should().Be(Now.AddDays(1));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task OturumBoyutuSinirDisindaysa_DogrulamaHatasiDoner(int limit)
    {
        var user = AddUser(_db, "a@test");

        await FluentActions.Awaiting(() => _sut.GetDueCardsAsync(user.Id, null, limit))
            .Should().ThrowAsync<BusinessValidationException>();
    }

    [Fact]
    public async Task GunlukHatirlatmaSorgusu_YalnizcaZamaniGelenKartiOlanKullanicilariDondurur()
    {
        var a = AddUser(_db, "a@test");
        var b = AddUser(_db, "b@test");
        var (_, cardsA) = AddDeck(_db, a, 2);
        var (_, cardsB) = AddDeck(_db, b, 1);
        _db.FlashcardReviewStates.AddRange(
            new FlashcardReviewState { UserId = a.Id, FlashcardId = cardsA[0].Id, Box = 1, DueAt = Now.AddHours(-1) },
            new FlashcardReviewState { UserId = a.Id, FlashcardId = cardsA[1].Id, Box = 3, DueAt = Now.AddHours(-2) },
            new FlashcardReviewState { UserId = b.Id, FlashcardId = cardsB[0].Id, Box = 2, DueAt = Now.AddDays(1) });
        await _db.SaveChangesAsync();

        var reminders = await new FlashcardReviewRepository(_db).GetDueRemindersAsync(Now);

        reminders.Should().ContainSingle().Which.Should().Be(new DueReminderRow(a.Id, 2));
    }
}

public class ReviewReminderTests
{
    private readonly AppDbContext _db = TestHelpers.CreateDb();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 25, 16, 0, 0, TimeSpan.Zero));

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private ReviewReminderService CreateService(IReviewReminderSender sender) =>
        new(new FlashcardReviewRepository(_db), new UserRepository(_db), new GenericRepository<Notification>(_db),
            sender, _clock, NullLogger<ReviewReminderService>.Instance);

    private User UserWithDueCards(string email, int dueCount)
    {
        var user = ReviewServiceTests.AddUser(_db, email);
        var (_, cards) = ReviewServiceTests.AddDeck(_db, user, dueCount);
        foreach (var c in cards)
            _db.FlashcardReviewStates.Add(new FlashcardReviewState { UserId = user.Id, FlashcardId = c.Id, Box = 2, DueAt = Now.AddHours(-1) });
        _db.SaveChanges();
        return user;
    }

    [Fact]
    public async Task Hatirlatma_TekrarBildirimiOlarakGider()
    {
        var user = UserWithDueCards("a@test", 3);
        var sender = new NotificationReviewReminderSender(NotificationServiceTests.CreateService(_db));

        var sent = await CreateService(sender).SendDueRemindersAsync();

        sent.Should().Be(1);
        var n = await _db.Notifications.SingleAsync();
        n.UserId.Should().Be(user.Id);
        n.Type.Should().Be(NotificationType.ReviewReminder);
        n.Message.Should().Contain("3 bilgi kartın");
    }

    [Fact]
    public async Task AyardaKapatanAskidakiVeAyniGunHatirlatmaAlanKullaniciyaGonderilmez()
    {
        var acik = UserWithDueCards("acik@test", 1);
        var kapali = UserWithDueCards("kapali@test", 1);
        kapali.NotifyReviewReminders = false;
        var askida = UserWithDueCards("askida@test", 1);
        askida.IsSuspended = true;
        var bugunAldi = UserWithDueCards("aldi@test", 1);
        _db.Notifications.Add(new Notification { UserId = bugunAldi.Id, Title = "Tekrar zamanı", Message = "...", Type = NotificationType.ReviewReminder });
        await _db.SaveChangesAsync();
        var sender = new KaydedenGonderici();

        var sent = await CreateService(sender).SendDueRemindersAsync();

        sent.Should().Be(1);
        sender.Gonderilenler.Should().ContainSingle().Which.UserId.Should().Be(acik.Id);
    }

    [Fact]
    public async Task BirKullanicidakiHata_DigerlerininHatirlatmasiniEngellemez()
    {
        var a = UserWithDueCards("a@test", 1);
        var b = UserWithDueCards("b@test", 1);
        var sender = new KaydedenGonderici { HataVerilecek = a.Id };

        var sent = await CreateService(sender).SendDueRemindersAsync();

        sent.Should().Be(1);
        sender.Gonderilenler.Select(r => r.UserId).Should().Equal(b.Id);
    }

    private sealed class KaydedenGonderici : IReviewReminderSender
    {
        public List<DueReminder> Gonderilenler { get; } = [];
        public Guid? HataVerilecek { get; init; }

        public Task SendAsync(DueReminder reminder, CancellationToken ct = default)
        {
            if (reminder.UserId == HataVerilecek) throw new InvalidOperationException("Gönderilemedi");
            Gonderilenler.Add(reminder);
            return Task.CompletedTask;
        }
    }
}

public class AudioFileUrlTests
{
    private static AudioUrlSigner Signer() =>
        new(Options.Create(new JwtOptions { Secret = new string('s', 64) }));

    private static (long Expires, string Sig) Parse(string url)
    {
        var q = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri("http://x" + url).Query);
        return (long.Parse(q["expires"]!), q["sig"]!);
    }

    [Fact]
    public void DosyaBaglantisi_ImzasiDogrulanir_BaskaDosyayaKullanilamaz()
    {
        var signer = Signer();
        var url = signer.CreateFileUrl("audio/parts/abc/1.mp3");
        var (expires, sig) = Parse(url);

        url.Should().StartWith("/api/v1/audio/files?key=audio%2Fparts%2Fabc%2F1.mp3");
        signer.IsValidFile("audio/parts/abc/1.mp3", expires, sig).Should().BeTrue();
        signer.IsValidFile("audio/parts/abc/2.mp3", expires, sig).Should().BeFalse();
        signer.IsValidFile("audio/parts/abc/1.mp3", expires + 1, sig).Should().BeFalse();
    }

    [Fact]
    public void DosyaBaglantisi_SuresiDolunca_GecersizOlur()
    {
        var signer = Signer();
        var now = DateTimeOffset.UtcNow;
        var (expires, sig) = Parse(signer.CreateFileUrl("audio/parts/abc/1.mp3", now));

        signer.IsValidFile("audio/parts/abc/1.mp3", expires, sig, now.Add(AudioUrlSigner.Lifetime).AddMinutes(1))
            .Should().BeFalse();
    }
}
