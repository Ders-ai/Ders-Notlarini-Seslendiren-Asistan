using DersAsistani.Business.Concrete;
using DersAsistani.Core.Results;
using DersAsistani.DataAccess.Context;
using DersAsistani.DataAccess.Repositories.Concrete;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Learning;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace DersAsistani.Tests;

public class ReviewServiceTests
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero));
    private readonly ReviewService _sut;

    public ReviewServiceTests()
    {
        _sut = new ReviewService(new EfFlashcardDeckRepository(_db), new EfFlashcardReviewRepository(_db), _db, _clock);
    }

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    [Fact]
    public async Task Hic_tekrar_edilmemis_kartlar_yeni_olarak_listelenir()
    {
        var user = _db.AddUser("a@test");
        var (_, cards) = _db.AddDeck(user.Id, 3);

        var result = await _sut.GetDueCardsAsync(user.Id, null, 20);

        Assert.True(result.IsSuccess);
        Assert.Equal(cards.Select(c => c.Id), result.Data!.Select(c => c.CardId));
        Assert.All(result.Data!, c => { Assert.True(c.IsNew); Assert.Equal(1, c.Box); });
    }

    [Fact]
    public async Task Dogru_bilinen_kart_tekrar_gunune_kadar_listeden_cikar_sonra_geri_gelir()
    {
        var user = _db.AddUser("a@test");
        var (_, cards) = _db.AddDeck(user.Id, 1);

        var review = await _sut.SubmitAsync(user.Id, cards[0].Id, new SubmitReviewRequest(true));

        Assert.Equal(new ReviewResultDto(cards[0].Id, 1, 2, Now.AddDays(2), 2), review.Data);
        Assert.Empty((await _sut.GetDueCardsAsync(user.Id, null, 20)).Data!);

        _clock.Advance(TimeSpan.FromDays(2));
        var due = Assert.Single((await _sut.GetDueCardsAsync(user.Id, null, 20)).Data!);
        Assert.False(due.IsNew);
        Assert.Equal(2, due.Box);
    }

    [Fact]
    public async Task Ust_kutudaki_kart_yanlis_cevaplaninca_birinci_kutuya_doner_ve_unutma_sayilir()
    {
        var user = _db.AddUser("a@test");
        var (_, cards) = _db.AddDeck(user.Id, 1);
        await _sut.SubmitAsync(user.Id, cards[0].Id, new SubmitReviewRequest(true));
        await _sut.SubmitAsync(user.Id, cards[0].Id, new SubmitReviewRequest(true));

        var result = await _sut.SubmitAsync(user.Id, cards[0].Id, new SubmitReviewRequest(false));

        Assert.Equal(3, result.Data!.PreviousBox);
        Assert.Equal(1, result.Data.NewBox);
        var state = await _db.FlashcardReviewStates.SingleAsync();
        Assert.Equal((3, 2, 1), (state.ReviewCount, state.CorrectCount, state.LapseCount));
    }

    [Fact]
    public async Task Zamani_gecmis_kartlar_yeni_kartlardan_once_gelir()
    {
        var user = _db.AddUser("a@test");
        var (_, cards) = _db.AddDeck(user.Id, 3);
        // 3. kart daha önce yanlış cevaplanmış ve tekrar günü gelmiş olsun.
        _db.FlashcardReviewStates.Add(new FlashcardReviewState
        {
            UserId = user.Id, FlashcardId = cards[2].Id, Box = 1, DueAt = Now.AddHours(-3)
        });
        await _db.SaveChangesAsync();

        var due = (await _sut.GetDueCardsAsync(user.Id, null, 20)).Data!;

        Assert.Equal(new[] { cards[2].Id, cards[0].Id, cards[1].Id }, due.Select(c => c.CardId));
        Assert.False(due[0].IsNew);
    }

    [Fact]
    public async Task Ilerleme_kullaniciya_ozeldir_ve_baska_kullanicinin_kartina_erisilemez()
    {
        var owner = _db.AddUser("a@test");
        var other = _db.AddUser("b@test");
        var (deck, cards) = _db.AddDeck(owner.Id, 2);

        var submit = await _sut.SubmitAsync(other.Id, cards[0].Id, new SubmitReviewRequest(true));
        var stats = await _sut.GetDeckStatsAsync(other.Id, deck.Id);
        var dueForOther = await _sut.GetDueCardsAsync(other.Id, null, 20);
        var dueByDeck = await _sut.GetDueCardsAsync(other.Id, deck.Id, 20);

        Assert.Equal(ErrorType.NotFound, submit.ErrorType);
        Assert.Equal(ErrorType.NotFound, stats.ErrorType);
        Assert.Empty(dueForOther.Data!);
        Assert.Equal(ErrorType.NotFound, dueByDeck.ErrorType);
        Assert.Empty(_db.FlashcardReviewStates);
    }

    [Fact]
    public async Task Deste_ozeti_kutu_dagilimini_ve_ogrenilen_orani_dogru_hesaplar()
    {
        var user = _db.AddUser("a@test");
        var (deck, cards) = _db.AddDeck(user.Id, 4);
        _db.FlashcardReviewStates.AddRange(
            new FlashcardReviewState { UserId = user.Id, FlashcardId = cards[0].Id, Box = 5, DueAt = Now.AddDays(10) },
            new FlashcardReviewState { UserId = user.Id, FlashcardId = cards[1].Id, Box = 2, DueAt = Now.AddDays(-1) },
            new FlashcardReviewState { UserId = user.Id, FlashcardId = cards[2].Id, Box = 2, DueAt = Now.AddDays(1) });
        await _db.SaveChangesAsync();

        var stats = (await _sut.GetDeckStatsAsync(user.Id, deck.Id)).Data!;

        Assert.Equal(4, stats.TotalCards);
        Assert.Equal(1, stats.NewCards);
        Assert.Equal(2, stats.DueNow);                       // 1 gecikmiş + 1 yeni
        Assert.Equal(new[] { 0, 2, 0, 0, 1 }, stats.BoxCounts);
        Assert.Equal(25.0, stats.MasteredPercent);
        Assert.Equal(Now.AddDays(1), stats.NextDueAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task Oturum_boyutu_sinir_disindaysa_dogrulama_hatasi_doner(int limit)
    {
        var user = _db.AddUser("a@test");

        var result = await _sut.GetDueCardsAsync(user.Id, null, limit);

        Assert.Equal(ErrorType.Validation, result.ErrorType);
    }

    [Fact]
    public async Task Gunluk_hatirlatma_yalnizca_zamani_gelen_karti_olan_kullanicilari_dondurur()
    {
        var a = _db.AddUser("a@test");
        var b = _db.AddUser("b@test");
        var (_, cardsA) = _db.AddDeck(a.Id, 2);
        var (_, cardsB) = _db.AddDeck(b.Id, 1);
        _db.FlashcardReviewStates.AddRange(
            new FlashcardReviewState { UserId = a.Id, FlashcardId = cardsA[0].Id, Box = 1, DueAt = Now.AddHours(-1) },
            new FlashcardReviewState { UserId = a.Id, FlashcardId = cardsA[1].Id, Box = 3, DueAt = Now.AddHours(-2) },
            new FlashcardReviewState { UserId = b.Id, FlashcardId = cardsB[0].Id, Box = 2, DueAt = Now.AddDays(1) });
        await _db.SaveChangesAsync();

        var reminders = await new EfFlashcardReviewRepository(_db).GetDueRemindersAsync(Now);

        Assert.Equal(new DueReminder(a.Id, 2), Assert.Single(reminders));
    }
}
