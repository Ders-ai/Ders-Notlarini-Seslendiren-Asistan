using DersAsistani.Business.Abstract;
using DersAsistani.Entities.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DersAsistani.API.Controllers;

/// <summary>Aralıklı tekrar oturumu (Leitner kutu sistemi).</summary>
[Authorize]
[Route("api/reviews")]
public class ReviewsController(IReviewService reviewService) : ApiControllerBase
{
    /// <summary>Tekrar zamanı gelmiş kartlar (önce gecikmiş olanlar, sonra yeni kartlar). deckId verilmezse tüm desteler.</summary>
    [HttpGet("due")]
    [ProducesResponseType<List<DueCardDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Due([FromQuery] Guid? deckId, [FromQuery] int limit = 20, CancellationToken ct = default) =>
        FromResult(await reviewService.GetDueCardsAsync(CurrentUserId, deckId, limit, ct));

    /// <summary>Karta verilen cevabı kaydeder; kartın yeni kutusunu ve bir sonraki tekrar zamanını döner.</summary>
    [HttpPost("{cardId:guid}")]
    [ProducesResponseType<ReviewResultDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Submit(Guid cardId, SubmitReviewRequest request, CancellationToken ct) =>
        FromResult(await reviewService.SubmitAsync(CurrentUserId, cardId, request, ct));
}
