using DersAsistani.API.Infrastructure;
using DersAsistani.Business.Abstract;
using DersAsistani.Entities.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DersAsistani.API.Controllers;

/// <summary>
/// Yalnızca Python AI servisinin çağırdığı uç noktalar. Kullanıcı JWT'si yerine
/// X-Api-Key başlığı ile korunur; mobil uygulama bu uç noktaları kullanmaz.
/// </summary>
[AllowAnonymous]
[ApiKey]
[Route("api/internal/documents")]
[ApiExplorerSettings(GroupName = "internal")]
public class InternalDocumentsController(IDocumentService documentService) : ApiControllerBase
{
    [HttpPost("{id:guid}/processing-result")]
    public async Task<IActionResult> ProcessingResult(Guid id, ProcessingResultRequest request, CancellationToken ct) =>
        FromResult(await documentService.ApplyProcessingResultAsync(id, request, ct));
}
