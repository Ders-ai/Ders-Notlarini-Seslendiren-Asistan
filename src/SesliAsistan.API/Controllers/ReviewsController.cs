using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SesliAsistan.API.Extensions;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Services;

namespace SesliAsistan.API.Controllers;

/// <summary>Hafta 8 (FG-6): Leitner kutu sistemiyle aralıklı tekrar oturumu ve deste tekrar özeti.</summary>
[ApiController]
[Authorize(Policy = "StudentOrAdmin")]
[Produces("application/json")]
public class ReviewsController : ControllerBase
{
    private readonly IReviewService _reviews;

    public ReviewsController(IReviewService reviews) => _reviews = reviews;

    /// <summary>
    /// "Bugün tekrar et" listesi: önce tekrar zamanı en çok geçmiş kartlar, sonra hiç çalışılmamış kartlar.
    /// deckId verilmezse tüm desteler; limit 1–50 (varsayılan 20).
    /// </summary>
    [HttpGet("api/v1/reviews/due")]
    [ProducesResponseType<IReadOnlyList<DueCardDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<DueCardDto>>> GetDue(
        [FromQuery] Guid? deckId,
        [FromQuery] int limit = ReviewService.DefaultSessionSize,
        CancellationToken ct = default) =>
        Ok(await _reviews.GetDueCardsAsync(User.GetUserId(), deckId, limit, ct));

    /// <summary>Karta verilen cevabı ("Biliyorum" = true, "Tekrar et" = false) kaydeder; yeni kutu ve sonraki tekrar zamanı döner.</summary>
    [HttpPost("api/v1/reviews/{cardId:guid}")]
    [ProducesResponseType<ReviewResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReviewResultDto>> Submit(Guid cardId, [FromBody] SubmitReviewRequest request, CancellationToken ct) =>
        Ok(await _reviews.SubmitAsync(User.GetUserId(), cardId, request, ct));

    /// <summary>Destedeki kartların kutulara dağılımı, yeni ve bugün tekrar edilecek kart sayısı, öğrenilen oran.</summary>
    [HttpGet("api/v1/decks/{id:guid}/review-stats")]
    [ProducesResponseType<DeckReviewStatsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DeckReviewStatsDto>> GetDeckStats(Guid id, CancellationToken ct) =>
        Ok(await _reviews.GetDeckStatsAsync(User.GetUserId(), id, ct));
}
