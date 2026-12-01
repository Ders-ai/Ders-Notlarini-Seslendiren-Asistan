using DersAsistani.Business.Abstract;
using DersAsistani.Entities.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DersAsistani.API.Controllers;

[Authorize]
public class DocumentsController(IDocumentService documentService) : ApiControllerBase
{
    /// <summary>PDF veya DOCX ders notu yükler; belge AI servisine işlenmek üzere gönderilir.</summary>
    [HttpPost]
    [RequestSizeLimit(25 * 1024 * 1024)]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Upload(IFormFile file, [FromForm] string? title, CancellationToken ct)
    {
        await using var stream = file.OpenReadStream();
        var command = new UploadDocumentCommand(title ?? string.Empty, file.FileName, file.Length, stream);
        return FromResult(await documentService.UploadAsync(CurrentUserId, command, ct));
    }

    [HttpGet]
    [ProducesResponseType<List<DocumentDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ListMine(CancellationToken ct) =>
        FromResult(await documentService.ListMineAsync(CurrentUserId, ct));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct) =>
        FromResult(await documentService.GetAsync(CurrentUserId, id, ct));

    /// <summary>Konu ağacı (zihin haritası). Belge "Ready" durumunda değilse 409 döner.</summary>
    [HttpGet("{id:guid}/tree")]
    [ProducesResponseType<List<SectionNodeDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Tree(Guid id, CancellationToken ct) =>
        FromResult(await documentService.GetTreeAsync(CurrentUserId, id, ct));

    /// <summary>Konu ağacında seçilen bölümün metni (seslendirme girdisi). Belge "Ready" değilse 409 döner.</summary>
    [HttpGet("{id:guid}/sections/{sectionId:guid}")]
    [ProducesResponseType<SectionContentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Section(Guid id, Guid sectionId, CancellationToken ct) =>
        FromResult(await documentService.GetSectionAsync(CurrentUserId, id, sectionId, ct));

    /// <summary>Hatalı belgeyi yeniden işleme kuyruğuna alır.</summary>
    [HttpPost("{id:guid}/reprocess")]
    [ProducesResponseType<DocumentDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Reprocess(Guid id, CancellationToken ct) =>
        FromResult(await documentService.ReprocessAsync(CurrentUserId, id, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        FromResult(await documentService.DeleteAsync(CurrentUserId, id, ct));
}
