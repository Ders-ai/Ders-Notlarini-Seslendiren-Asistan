using System.Text.Json;
using DersAsistani.Business.Abstract;
using DersAsistani.Business.Options;
using DersAsistani.Core.DataAccess;
using DersAsistani.Core.Results;
using DersAsistani.DataAccess.Repositories.Abstract;
using DersAsistani.Entities.Documents;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Enums;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Options;

namespace DersAsistani.Business.Concrete;

public class DocumentService(
    IDocumentRepository documents,
    IUnitOfWork unitOfWork,
    IFileStorage storage,
    IAiProcessingClient aiClient,
    IDistributedCache cache,
    IOptions<StorageOptions> storageOptions) : IDocumentService
{
    private static readonly DistributedCacheEntryOptions TreeCacheOptions =
        new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30) };

    private static string TreeCacheKey(Guid documentId) => $"doc:{documentId}:tree";

    public async Task<ServiceResult<DocumentDto>> UploadAsync(Guid userId, UploadDocumentCommand command, CancellationToken ct = default)
    {
        var extension = Path.GetExtension(command.FileName).ToLowerInvariant();
        DocumentFileType? fileType = extension switch
        {
            ".pdf" => DocumentFileType.Pdf,
            ".docx" => DocumentFileType.Docx,
            _ => null
        };
        if (fileType is null)
            return ServiceResult<DocumentDto>.Fail(ErrorType.Validation, "Yalnızca .pdf ve .docx dosyaları yüklenebilir.");

        var maxBytes = storageOptions.Value.MaxFileSizeMb * 1024L * 1024L;
        if (command.Length == 0 || command.Length > maxBytes)
            return ServiceResult<DocumentDto>.Fail(ErrorType.Validation, $"Dosya boyutu 0 ile {storageOptions.Value.MaxFileSizeMb} MB arasında olmalı.");

        var document = new Document
        {
            OwnerId = userId,
            Title = string.IsNullOrWhiteSpace(command.Title) ? Path.GetFileNameWithoutExtension(command.FileName) : command.Title.Trim(),
            OriginalFileName = Path.GetFileName(command.FileName),
            FileType = fileType.Value,
            FileSizeBytes = command.Length
        };
        // Dosya adı kullanıcıdan değil Id'den türetilir (path traversal'a karşı).
        document.StoragePath = await storage.SaveAsync($"{userId}/{document.Id}{extension}", command.Content, ct);

        await documents.AddAsync(document, ct);
        await unitOfWork.SaveChangesAsync(ct);

        await StartProcessingAsync(document, ct);

        return ServiceResult<DocumentDto>.Ok(ToDto(document));
    }

    public async Task<ServiceResult<List<DocumentDto>>> ListMineAsync(Guid userId, CancellationToken ct = default)
    {
        var list = await documents.ListByOwnerAsync(userId, ct);
        return ServiceResult<List<DocumentDto>>.Ok(list.Select(ToDto).ToList());
    }

    public async Task<ServiceResult<DocumentDto>> GetAsync(Guid userId, Guid documentId, CancellationToken ct = default)
    {
        var document = await documents.GetByIdAsync(documentId, ct);
        if (document is null || document.OwnerId != userId)
            return ServiceResult<DocumentDto>.Fail(ErrorType.NotFound, "Belge bulunamadı.");
        return ServiceResult<DocumentDto>.Ok(ToDto(document));
    }

    public async Task<ServiceResult<List<SectionNodeDto>>> GetTreeAsync(Guid userId, Guid documentId, CancellationToken ct = default)
    {
        var document = await documents.GetByIdAsync(documentId, ct);
        if (document is null || document.OwnerId != userId)
            return ServiceResult<List<SectionNodeDto>>.Fail(ErrorType.NotFound, "Belge bulunamadı.");
        if (document.Status != DocumentStatus.Ready)
            return ServiceResult<List<SectionNodeDto>>.Fail(ErrorType.Conflict, NotReadyMessage(document));

        // Konu ağacı sık okunur, nadiren değişir: Redis'te tutulur.
        var cached = await cache.GetStringAsync(TreeCacheKey(documentId), ct);
        if (cached is not null)
            return ServiceResult<List<SectionNodeDto>>.Ok(JsonSerializer.Deserialize<List<SectionNodeDto>>(cached)!);

        var sections = await documents.GetSectionsAsync(documentId, ct);
        var tree = BuildTree(sections, parentId: null);

        await cache.SetStringAsync(TreeCacheKey(documentId), JsonSerializer.Serialize(tree), TreeCacheOptions, ct);
        return ServiceResult<List<SectionNodeDto>>.Ok(tree);
    }

    public async Task<ServiceResult> DeleteAsync(Guid userId, Guid documentId, CancellationToken ct = default)
    {
        var document = await documents.GetByIdAsync(documentId, ct);
        if (document is null || document.OwnerId != userId)
            return ServiceResult.Fail(ErrorType.NotFound, "Belge bulunamadı.");

        documents.Remove(document);
        await unitOfWork.SaveChangesAsync(ct);
        await storage.DeleteAsync(document.StoragePath, ct);
        await cache.RemoveAsync(TreeCacheKey(documentId), ct);
        return ServiceResult.Ok();
    }

    public async Task<ServiceResult<SectionContentDto>> GetSectionAsync(Guid userId, Guid documentId, Guid sectionId, CancellationToken ct = default)
    {
        var document = await documents.GetByIdAsync(documentId, ct);
        if (document is null || document.OwnerId != userId)
            return ServiceResult<SectionContentDto>.Fail(ErrorType.NotFound, "Belge bulunamadı.");
        if (document.Status != DocumentStatus.Ready)
            return ServiceResult<SectionContentDto>.Fail(ErrorType.Conflict, NotReadyMessage(document));

        var section = (await documents.GetSectionsAsync(documentId, ct)).FirstOrDefault(s => s.Id == sectionId);
        if (section is null)
            return ServiceResult<SectionContentDto>.Fail(ErrorType.NotFound, "Bölüm bulunamadı.");

        return ServiceResult<SectionContentDto>.Ok(new SectionContentDto(section.Id, documentId, section.Title, section.Level, section.Content));
    }

    public async Task<ServiceResult<DocumentDto>> ReprocessAsync(Guid userId, Guid documentId, CancellationToken ct = default)
    {
        var document = await documents.GetByIdAsync(documentId, ct);
        if (document is null || document.OwnerId != userId)
            return ServiceResult<DocumentDto>.Fail(ErrorType.NotFound, "Belge bulunamadı.");
        if (document.Status == DocumentStatus.Processing)
            return ServiceResult<DocumentDto>.Fail(ErrorType.Conflict, "Belge zaten işleniyor.");

        await StartProcessingAsync(document, ct);
        return ServiceResult<DocumentDto>.Ok(ToDto(document));
    }

    public async Task<ServiceResult> ApplyProcessingResultAsync(Guid documentId, ProcessingResultRequest result, CancellationToken ct = default)
    {
        var document = await documents.GetByIdAsync(documentId, ct);
        if (document is null)
            return ServiceResult.Fail(ErrorType.NotFound, "Belge bulunamadı.");

        if (!result.Success)
        {
            document.Status = DocumentStatus.Failed;
            document.ProcessingError = result.Error;
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult.Ok();
        }

        var flat = new List<DocumentSection>();
        Flatten(result.Sections ?? [], documentId, parentId: null, level: 1, flat);
        await documents.ReplaceSectionsAsync(documentId, flat, ct);

        document.Status = DocumentStatus.Ready;
        document.ProcessingError = null;
        await unitOfWork.SaveChangesAsync(ct);
        await cache.RemoveAsync(TreeCacheKey(documentId), ct);
        return ServiceResult.Ok();
    }

    /// <summary>
    /// Durum, işleme isteğinden ÖNCE "Processing" olarak kaydedilir; aksi halde arka plan işleyicisi
    /// "Ready" yazdıktan sonra bu metot durumu tekrar "Processing"e çekebilirdi (yarış durumu).
    /// İstek gönderilemezse (ör. dış servis kapalı) durum "Uploaded"a geri alınır.
    /// </summary>
    private async Task StartProcessingAsync(Document document, CancellationToken ct)
    {
        var previous = document.Status;
        document.Status = DocumentStatus.Processing;
        document.ProcessingError = null;
        await unitOfWork.SaveChangesAsync(ct);

        if (!await aiClient.RequestDocumentProcessingAsync(document.Id, document.StoragePath, ct))
        {
            document.Status = previous == DocumentStatus.Processing ? DocumentStatus.Uploaded : previous;
            await unitOfWork.SaveChangesAsync(ct);
        }
    }

    private static void Flatten(IReadOnlyList<SectionInput> inputs, Guid documentId, Guid? parentId, int level, List<DocumentSection> output)
    {
        for (var i = 0; i < inputs.Count; i++)
        {
            var section = new DocumentSection
            {
                DocumentId = documentId,
                ParentSectionId = parentId,
                Title = inputs[i].Title,
                Content = inputs[i].Content,
                Level = level,
                Order = i
            };
            output.Add(section);
            Flatten(inputs[i].Children ?? [], documentId, section.Id, level + 1, output);
        }
    }

    private static List<SectionNodeDto> BuildTree(List<DocumentSection> all, Guid? parentId) =>
        all.Where(s => s.ParentSectionId == parentId)
           .OrderBy(s => s.Order)
           .Select(s => new SectionNodeDto(s.Id, s.Title, s.Level, s.Order, BuildTree(all, s.Id)))
           .ToList();

    private static string NotReadyMessage(Document document) =>
        document.Status == DocumentStatus.Failed
            ? $"Belge işlenemedi: {document.ProcessingError}"
            : "Belge henüz işlenmedi.";

    private static DocumentDto ToDto(Document d) =>
        new(d.Id, d.Title, d.OriginalFileName, d.FileType, d.FileSizeBytes, d.Status, d.CreatedAt, d.ProcessingError);
}
