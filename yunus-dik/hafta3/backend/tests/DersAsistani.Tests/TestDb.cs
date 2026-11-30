using DersAsistani.DataAccess.Context;
using DersAsistani.Entities.Documents;
using DersAsistani.Entities.Enums;
using DersAsistani.Entities.Identity;
using DersAsistani.Entities.Learning;
using Microsoft.EntityFrameworkCore;

namespace DersAsistani.Tests;

/// <summary>Her test için ayrı, bellek içi veritabanı.</summary>
internal static class TestDb
{
    public static AppDbContext Create() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    public static User AddUser(this AppDbContext db, string email)
    {
        var user = new User { FullName = email, Email = email, PasswordHash = "x" };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    }

    public static Document AddDocument(this AppDbContext db, Guid ownerId)
    {
        var doc = new Document
        {
            OwnerId = ownerId, Title = "Ders 1", OriginalFileName = "ders1.pdf",
            StoragePath = "x/ders1.pdf", FileType = DocumentFileType.Pdf, FileSizeBytes = 10
        };
        db.Documents.Add(doc);
        db.SaveChanges();
        return doc;
    }

    public static (FlashcardDeck Deck, List<Flashcard> Cards) AddDeck(this AppDbContext db, Guid ownerId, int cardCount, DateTime? createdAt = null)
    {
        var deck = new FlashcardDeck { OwnerId = ownerId, Title = "Deste", CreatedAt = createdAt ?? DateTime.UtcNow };
        for (var i = 1; i <= cardCount; i++)
            deck.Cards.Add(new Flashcard { Front = $"Soru {i}", Back = $"Cevap {i}", Order = i });
        db.FlashcardDecks.Add(deck);
        db.SaveChanges();
        return (deck, deck.Cards.OrderBy(c => c.Order).ToList());
    }
}
