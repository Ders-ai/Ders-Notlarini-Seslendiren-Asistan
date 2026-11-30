using DersAsistani.Business.Concrete;
using DersAsistani.Core.Results;
using DersAsistani.DataAccess.Context;
using DersAsistani.DataAccess.Repositories.Concrete;
using DersAsistani.Entities.Dtos;

namespace DersAsistani.Tests;

public class FlashcardDeckServiceTests
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly FlashcardDeckService _sut;

    public FlashcardDeckServiceTests()
    {
        _sut = new FlashcardDeckService(new EfFlashcardDeckRepository(_db), new EfDocumentRepository(_db), _db);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Bos_deste_adi_reddedilir(string title)
    {
        var user = _db.AddUser("a@test");

        var result = await _sut.CreateAsync(user.Id, new CreateDeckRequest(title, null));

        Assert.Equal(ErrorType.Validation, result.ErrorType);
    }

    [Fact]
    public async Task Baska_kullanicinin_belgesine_deste_baglanamaz()
    {
        var owner = _db.AddUser("a@test");
        var other = _db.AddUser("b@test");
        var doc = _db.AddDocument(owner.Id);

        var result = await _sut.CreateAsync(other.Id, new CreateDeckRequest("Deste", doc.Id));

        Assert.Equal(ErrorType.NotFound, result.ErrorType);
    }

    [Fact]
    public async Task Eklenen_kartlar_sirayla_numaralanir_ve_listede_kart_sayisi_gorunur()
    {
        var user = _db.AddUser("a@test");
        var deck = (await _sut.CreateAsync(user.Id, new CreateDeckRequest(" Biyoloji ", null))).Data!;

        var c1 = await _sut.AddCardAsync(user.Id, deck.Id, new CreateFlashcardRequest("Hücre nedir?", "Canlının en küçük birimi"));
        var c2 = await _sut.AddCardAsync(user.Id, deck.Id, new CreateFlashcardRequest("DNA nedir?", "Kalıtım molekülü"));
        var list = (await _sut.ListMineAsync(user.Id)).Data!;

        Assert.Equal((1, 2), (c1.Data!.Order, c2.Data!.Order));
        var item = Assert.Single(list);
        Assert.Equal(("Biyoloji", 2), (item.Title, item.CardCount));
    }

    [Fact]
    public async Task Baska_kullanicinin_destesine_kart_eklenemez_ve_deste_gorulemez()
    {
        var owner = _db.AddUser("a@test");
        var other = _db.AddUser("b@test");
        var (deck, _) = _db.AddDeck(owner.Id, 1);

        var add = await _sut.AddCardAsync(other.Id, deck.Id, new CreateFlashcardRequest("S", "C"));
        var get = await _sut.GetAsync(other.Id, deck.Id);

        Assert.Equal(ErrorType.NotFound, add.ErrorType);
        Assert.Equal(ErrorType.NotFound, get.ErrorType);
    }
}
