using DersAsistani.Business.Abstract;
using DersAsistani.Core.DataAccess;
using DersAsistani.Core.Results;
using DersAsistani.DataAccess.Repositories.Abstract;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Learning;

namespace DersAsistani.Business.Concrete;

public class FlashcardDeckService(
    IFlashcardDeckRepository decks,
    IDocumentRepository documents,
    IUnitOfWork unitOfWork) : IFlashcardDeckService
{
    public async Task<ServiceResult<DeckDto>> CreateAsync(Guid userId, CreateDeckRequest request, CancellationToken ct = default)
    {
        var title = request.Title?.Trim();
        if (string.IsNullOrEmpty(title) || title.Length > 200)
            return ServiceResult<DeckDto>.Fail(ErrorType.Validation, "Deste adı 1-200 karakter olmalı.");

        if (request.DocumentId is { } documentId &&
            !await documents.AnyAsync(d => d.Id == documentId && d.OwnerId == userId, ct))
            return ServiceResult<DeckDto>.Fail(ErrorType.NotFound, "Belge bulunamadı.");

        var deck = new FlashcardDeck { OwnerId = userId, Title = title, DocumentId = request.DocumentId };
        await decks.AddAsync(deck, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult<DeckDto>.Ok(new DeckDto(deck.Id, deck.Title, deck.DocumentId, deck.Visibility, 0, deck.CreatedAt));
    }

    public async Task<ServiceResult<List<DeckDto>>> ListMineAsync(Guid userId, CancellationToken ct = default) =>
        ServiceResult<List<DeckDto>>.Ok(await decks.ListByOwnerAsync(userId, ct));

    public async Task<ServiceResult<DeckDetailDto>> GetAsync(Guid userId, Guid deckId, CancellationToken ct = default)
    {
        var deck = await decks.GetWithCardsAsync(deckId, ct);
        if (deck is null || deck.OwnerId != userId)
            return ServiceResult<DeckDetailDto>.Fail(ErrorType.NotFound, "Deste bulunamadı.");

        var cards = deck.Cards.Select(c => new FlashcardDto(c.Id, c.Front, c.Back, c.Order)).ToList();
        return ServiceResult<DeckDetailDto>.Ok(new DeckDetailDto(deck.Id, deck.Title, deck.DocumentId, deck.Visibility, cards));
    }

    public async Task<ServiceResult<FlashcardDto>> AddCardAsync(Guid userId, Guid deckId, CreateFlashcardRequest request, CancellationToken ct = default)
    {
        var front = request.Front?.Trim();
        var back = request.Back?.Trim();
        if (string.IsNullOrEmpty(front) || front.Length > 1000 || string.IsNullOrEmpty(back) || back.Length > 2000)
            return ServiceResult<FlashcardDto>.Fail(ErrorType.Validation, "Kartın ön yüzü 1-1000, arka yüzü 1-2000 karakter olmalı.");

        if (!await decks.AnyAsync(d => d.Id == deckId && d.OwnerId == userId, ct))
            return ServiceResult<FlashcardDto>.Fail(ErrorType.NotFound, "Deste bulunamadı.");

        var card = new Flashcard
        {
            DeckId = deckId,
            Front = front,
            Back = back,
            Order = await decks.GetNextCardOrderAsync(deckId, ct)
        };
        await decks.AddCardAsync(card, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult<FlashcardDto>.Ok(new FlashcardDto(card.Id, card.Front, card.Back, card.Order));
    }
}
