using DersAsistani.Business.Abstract;
using DersAsistani.Entities.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DersAsistani.API.Controllers;

/// <summary>Bilgi kartı desteleri ve deste bazında aralıklı tekrar özeti.</summary>
[Authorize]
[Route("api/decks")]
public class DecksController(IFlashcardDeckService deckService, IReviewService reviewService) : ApiControllerBase
{
    [HttpPost]
    [ProducesResponseType<DeckDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(CreateDeckRequest request, CancellationToken ct) =>
        FromResult(await deckService.CreateAsync(CurrentUserId, request, ct));

    [HttpGet]
    [ProducesResponseType<List<DeckDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMine(CancellationToken ct) =>
        FromResult(await deckService.ListMineAsync(CurrentUserId, ct));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<DeckDetailDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        FromResult(await deckService.GetAsync(CurrentUserId, id, ct));

    [HttpPost("{id:guid}/cards")]
    [ProducesResponseType<FlashcardDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> AddCard(Guid id, CreateFlashcardRequest request, CancellationToken ct) =>
        FromResult(await deckService.AddCardAsync(CurrentUserId, id, request, ct));

    /// <summary>Destedeki kartların Leitner kutularına dağılımı, bugün tekrar edilecek ve öğrenilmiş kart oranı.</summary>
    [HttpGet("{id:guid}/review-stats")]
    [ProducesResponseType<DeckReviewStatsDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ReviewStats(Guid id, CancellationToken ct) =>
        FromResult(await reviewService.GetDeckStatsAsync(CurrentUserId, id, ct));
}
