using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

public class FlashcardService : IFlashcardService
{
    private readonly IFlashcardDeckRepository _decks;
    private readonly IGenericRepository<Flashcard> _cards;
    private readonly IDocumentRepository _documents;
    private readonly IGenericRepository<DocumentSection> _sections;
    private readonly IKeyTermExtractor _termExtractor;
    private readonly IDefinitionMatcher _definitionMatcher;
    private readonly ITtsService _ttsService;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<FlashcardService> _logger;
    private readonly ISharedContentAccess? _sharedAccess;

    private readonly IGenericRepository<FlashcardCorrection>? _corrections;
    private readonly IFlashcardContentGenerator? _contentGenerator;
    private readonly IFlashcardCorrectionSink? _correctionSink;

    /// <summary>Elle eklenen kartın ön ve arka yüzü için üst sınır (karakter).</summary>
    public const int MaxFrontLength = 500;
    public const int MaxBackLength = 4000;

    /// <summary>Dış üreticiden istenen kart sayısı.</summary>
    public const int GeneratedCardCount = 10;

    public FlashcardService(
        IFlashcardDeckRepository decks,
        IGenericRepository<Flashcard> cards,
        IDocumentRepository documents,
        IGenericRepository<DocumentSection> sections,
        IKeyTermExtractor termExtractor,
        IDefinitionMatcher definitionMatcher,
        ITtsService ttsService,
        IUnitOfWork uow,
        ILogger<FlashcardService> logger,
        ISharedContentAccess? sharedAccess = null,
        IGenericRepository<FlashcardCorrection>? corrections = null,
        IFlashcardContentGenerator? contentGenerator = null,
        IFlashcardCorrectionSink? correctionSink = null)
    {
        _correctionSink = correctionSink;
        _contentGenerator = contentGenerator;
        _corrections = corrections;
        _decks = decks;
        _cards = cards;
        _documents = documents;
        _sections = sections;
        _termExtractor = termExtractor;
        _definitionMatcher = definitionMatcher;
        _ttsService = ttsService;
        _uow = uow;
        _logger = logger;
        _sharedAccess = sharedAccess;
    }

    public async Task<FlashcardDeckDto> CreateFromSectionAsync(
        Guid userId,
        Guid documentId,
        Guid sectionId,
        CreateFlashcardsRequest? request,
        CancellationToken ct = default)
    {
        var doc = await _documents.GetByIdAsync(documentId, ct);
        if (doc is null || doc.OwnerId != userId)
            throw new NotFoundException("Belge bulunamadı.");

        var section = await _sections.Query().FirstOrDefaultAsync(s => s.Id == sectionId && s.DocumentId == documentId, ct);
        if (section is null)
            throw new NotFoundException("Bölüm bulunamadı.");

        var text = section.Content ?? string.Empty;

        var deckTitle = !string.IsNullOrWhiteSpace(request?.Title)
            ? request.Title.Trim()
            : $"{section.Title} - Bilgi Kartları";

        var deck = new FlashcardDeck
        {
            DocumentId = documentId,
            OwnerId = userId,
            Title = deckTitle,
            Privacy = PrivacyLevel.Private
        };

        // Önce dış üretici (kaynak kısıtlı GenAI kartları); kullanılamazsa kural tabanlı üretim
        var generated = await TryGenerateAsync(documentId, sectionId, text, ct);
        foreach (var card in generated)
        {
            deck.Cards.Add(new Flashcard
            {
                DeckId = deck.Id,
                Front = card.Front,
                Back = card.Back,
                OrderIndex = deck.Cards.Count,
                NeedsReview = card.NeedsReview
            });
        }

        if (generated.Count == 0)
        {
            int order = 0;
            foreach (var term in _termExtractor.ExtractKeyTerms(text, section.Title))
            {
                // Tanım kalıbıyla bulunmayan (kavramın geçtiği cümleden alınan) tanımlar düşük güvenli işaretlenir
                var match = _definitionMatcher.Match(term.Term, text);
                deck.Cards.Add(new Flashcard
                {
                    DeckId = deck.Id,
                    Front = term.Term,
                    Back = match?.Definition ?? $"{term.Term} kavramı bu bölümde açıklanmıştır.",
                    OrderIndex = order++,
                    NeedsReview = match is not { FromPattern: true }
                });
            }
        }

        // Eğer hiç terim çıkmadıysa en azından başlık için bir kart oluştur
        if (deck.Cards.Count == 0)
        {
            deck.Cards.Add(new Flashcard
            {
                DeckId = deck.Id,
                Front = section.Title,
                Back = text.Length > 200 ? text[..200] + "..." : text,
                OrderIndex = 0,
                NeedsReview = true
            });
        }

        await _decks.AddAsync(deck, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Kullanıcı {UserId} için {Count} kartlı deste oluşturuldu.", userId, deck.Cards.Count);

        return new FlashcardDeckDto(
            deck.Id,
            deck.DocumentId,
            sectionId,
            deck.Title,
            deck.Privacy,
            deck.CreatedAt,
            deck.Cards.Select(c => new FlashcardDto(c.Id, c.Front, c.Back, c.OrderIndex, c.NeedsReview)).ToList());
    }

    public async Task<IReadOnlyList<FlashcardDeckListItemDto>> GetUserDecksAsync(Guid userId, CancellationToken ct = default)
    {
        // Kart sayıları veritabanında sayılır; kartların kendisi yüklenmez
        var decks = await _decks.GetSummariesByOwnerAsync(userId, ct);
        return decks.Select(d => new FlashcardDeckListItemDto(
            d.Id,
            d.DocumentId,
            d.Title,
            d.CardCount,
            d.Privacy,
            d.CreatedAt)).ToList();
    }

    public async Task<FlashcardDeckDto> GetDeckAsync(Guid userId, Guid deckId, CancellationToken ct = default)
    {
        var deck = await _decks.GetWithCardsAsync(deckId, ct);
        // FG-7: Sahibi dışında, desteyi paylaşım kurallarına göre görebilen kullanıcılar da açabilir
        if (deck is null || !await CanViewDeckAsync(userId, deck, ct))
            throw new NotFoundException("Deste bulunamadı.");

        return new FlashcardDeckDto(
            deck.Id,
            deck.DocumentId,
            null,
            deck.Title,
            deck.Privacy,
            deck.CreatedAt,
            deck.Cards.Select(c => new FlashcardDto(c.Id, c.Front, c.Back, c.OrderIndex, c.NeedsReview)).ToList());
    }

    public async Task<FlashcardDto> UpdateCardAsync(Guid userId, Guid cardId, UpdateFlashcardRequest request, CancellationToken ct = default)
    {
        var card = await _cards.Query().Include(c => c.Deck).FirstOrDefaultAsync(c => c.Id == cardId, ct);
        if (card is null || card.Deck.OwnerId != userId)
            throw new NotFoundException("Kart bulunamadı.");

        if (string.IsNullOrWhiteSpace(request.Front) || string.IsNullOrWhiteSpace(request.Back))
            throw new BusinessValidationException("Card", "Kart ön ve arka yüzü boş olamaz.");

        var newFront = request.Front.Trim();
        var newBack = request.Back.Trim();

        // Kart gerçekten değiştiyse eski ve yeni hâli saklanır; tanım kalıplarını geliştirmek için kullanılır
        if (_corrections is not null && (newFront != card.Front || newBack != card.Back))
        {
            await _corrections.AddAsync(new FlashcardCorrection
            {
                FlashcardId = card.Id,
                UserId = userId,
                OldFront = card.Front,
                OldBack = card.Back,
                NewFront = newFront,
                NewBack = newBack,
                WasFlagged = card.NeedsReview
            }, ct);
        }

        var oldFront = card.Front;
        var oldBack = card.Back;
        var wasFlagged = card.NeedsReview;

        card.Front = newFront;
        card.Back = newBack;
        // Kullanıcı kartı düzelttiğinde "Düzenlemeniz önerilir" etiketi kalkar
        card.NeedsReview = false;

        _cards.Update(card);
        await _uow.SaveChangesAsync(ct);

        // Tanım değiştiyse düzeltme, tanım kalıbı çalışması için dışarıya da iletilir; hata kart güncellemesini bozmaz
        if (_correctionSink is not null && newBack != oldBack)
        {
            try
            {
                await _correctionSink.RecordAsync(oldFront, oldBack, newBack, wasFlagged, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Kart düzeltmesi düzeltme deposuna yazılamadı (kart {CardId}).", card.Id);
            }
        }

        return new FlashcardDto(card.Id, card.Front, card.Back, card.OrderIndex, card.NeedsReview);
    }

    public async Task<FlashcardDto> AddCardAsync(Guid userId, Guid deckId, CreateFlashcardRequest request, CancellationToken ct = default)
    {
        if (!await _decks.Query().AnyAsync(d => d.Id == deckId && d.OwnerId == userId, ct))
            throw new NotFoundException("Deste bulunamadı.");

        var front = request.Front?.Trim() ?? "";
        var back = request.Back?.Trim() ?? "";
        if (front.Length == 0 || back.Length == 0)
            throw new BusinessValidationException("Card", "Kart ön ve arka yüzü boş olamaz.");
        if (front.Length > MaxFrontLength || back.Length > MaxBackLength)
            throw new BusinessValidationException("Card", $"Ön yüz en fazla {MaxFrontLength}, arka yüz en fazla {MaxBackLength} karakter olabilir.");

        var nextOrder = await _cards.Query().Where(c => c.DeckId == deckId).Select(c => (int?)c.OrderIndex).MaxAsync(ct) ?? -1;
        var card = new Flashcard { DeckId = deckId, Front = front, Back = back, OrderIndex = nextOrder + 1 };
        await _cards.AddAsync(card, ct);
        await _uow.SaveChangesAsync(ct);

        return new FlashcardDto(card.Id, card.Front, card.Back, card.OrderIndex, card.NeedsReview);
    }

    public async Task DeleteCardAsync(Guid userId, Guid cardId, CancellationToken ct = default)
    {
        var card = await _cards.Query().Include(c => c.Deck).FirstOrDefaultAsync(c => c.Id == cardId, ct);
        if (card is null || card.Deck.OwnerId != userId)
            throw new NotFoundException("Kart bulunamadı.");

        // Kartın tekrar ilerlemesi (flashcard_review_states) veritabanında kademeli silinir
        _cards.Remove(card);
        await _uow.SaveChangesAsync(ct);
    }

    private async Task<IReadOnlyList<GeneratedFlashcard>> TryGenerateAsync(
        Guid documentId, Guid sectionId, string text, CancellationToken ct)
    {
        if (_contentGenerator is null || string.IsNullOrWhiteSpace(text))
            return [];

        try
        {
            return (await _contentGenerator.GenerateAsync(documentId, sectionId, GeneratedCardCount, ct))
                .Where(c => !string.IsNullOrWhiteSpace(c.Front) && !string.IsNullOrWhiteSpace(c.Back))
                .ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Kart üretici kullanılamadı; kural tabanlı kartlar üretiliyor.");
            return [];
        }
    }

    public async Task DeleteDeckAsync(Guid userId, Guid deckId, CancellationToken ct = default)
    {
        var deck = await _decks.GetByIdAsync(deckId, ct);
        if (deck is null || deck.OwnerId != userId)
            throw new NotFoundException("Deste bulunamadı.");

        _decks.Remove(deck);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task<AudioResultDto> SynthesizeCardAudioAsync(
        Guid userId,
        Guid cardId,
        string side,
        string? voice,
        decimal? speed,
        CancellationToken ct = default)
    {
        var card = await _cards.Query().Include(c => c.Deck).FirstOrDefaultAsync(c => c.Id == cardId, ct);
        if (card is null || !await CanViewDeckAsync(userId, card.Deck, ct))
            throw new NotFoundException("Kart bulunamadı.");

        var textToRead = side.Equals("back", StringComparison.OrdinalIgnoreCase) ? card.Back : card.Front;

        // Kartın seçilen yüzü seslendirilir; aynı metin daha önce üretildiyse ses önbellekten gelir
        return await _ttsService.SynthesizeTextAudioAsync(card.Deck.DocumentId, textToRead, voice, speed, ct);
    }

    private async Task<bool> CanViewDeckAsync(Guid userId, FlashcardDeck deck, CancellationToken ct) =>
        deck.OwnerId == userId ||
        (_sharedAccess is not null &&
         await _sharedAccess.CanViewAsync(userId, SharedContentType.FlashcardDeck, deck.Id, deck.OwnerId, ct));
}
