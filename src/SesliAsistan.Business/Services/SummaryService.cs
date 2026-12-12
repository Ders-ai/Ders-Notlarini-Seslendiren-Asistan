using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

public class SummaryService : ISummaryService
{
    private readonly ISummaryRepository _summaries;
    private readonly IDocumentRepository _documents;
    private readonly IGenericRepository<DocumentSection> _sections;
    private readonly ITextRankSummarizer _summarizer;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<SummaryService> _logger;
    private readonly ISharedContentAccess? _sharedAccess;
    private readonly ITitleAwareSummarizer? _titleAwareSummarizer;

    public SummaryService(
        ISummaryRepository summaries,
        IDocumentRepository documents,
        IGenericRepository<DocumentSection> sections,
        ITextRankSummarizer summarizer,
        IUnitOfWork uow,
        ILogger<SummaryService> logger,
        ISharedContentAccess? sharedAccess = null,
        ITitleAwareSummarizer? titleAwareSummarizer = null)
    {
        _titleAwareSummarizer = titleAwareSummarizer;
        _summaries = summaries;
        _documents = documents;
        _sections = sections;
        _summarizer = summarizer;
        _uow = uow;
        _logger = logger;
        _sharedAccess = sharedAccess;
    }

    public async Task<SummaryDto> CreateSummaryAsync(
        Guid userId, Guid documentId, Guid sectionId, SummaryLength length, CancellationToken ct = default)
    {
        var document = await _documents.GetByIdAsync(documentId, ct);
        if (document is null || document.OwnerId != userId)
            throw new NotFoundException("Belge bulunamadı.");

        var section = await _sections.Query()
            .FirstOrDefaultAsync(s => s.Id == sectionId && s.DocumentId == documentId, ct);

        if (section is null)
            throw new NotFoundException("Bölüm bulunamadı.");

        // Başlığı kullanan özetleyici kayıtlıysa (yapay zekâ modülü) o tercih edilir
        var summaryText = _titleAwareSummarizer?.Summarize(section.Content, section.Title, length)
                          ?? _summarizer.Summarize(section.Content, length);

        // FG-4: Aynı bölüm aynı uzunlukta tekrar istendiğinde yeni kayıt açılmaz, mevcut özet döner.
        // Özet metni aynı kaldığı için seslendirmesi de ses önbelleğinden gelir.
        var summary = await _summaries.FindSameAsync(userId, documentId, length, summaryText, ct);
        if (summary is not null)
        {
            _logger.LogInformation("Özet önbellekten döndü: {SummaryId}", summary.Id);
        }
        else
        {
            summary = new Summary
            {
                DocumentId = documentId,
                OwnerId = userId,
                Length = length,
                Content = summaryText,
                Privacy = PrivacyLevel.Private
            };

            await _summaries.AddAsync(summary, ct);
            await _uow.SaveChangesAsync(ct);

            _logger.LogInformation("Özet oluşturuldu: Belge {DocId}, Bölüm {SecId}, Uzunluk: {Len}",
                documentId, sectionId, length);
        }

        return new SummaryDto(
            summary.Id,
            summary.DocumentId,
            sectionId,
            summary.Length,
            summary.Content,
            summary.CreatedAt);
    }

    public async Task<SummaryDto> GetSummaryAsync(Guid userId, Guid summaryId, CancellationToken ct = default)
    {
        var summary = await _summaries.GetByIdAsync(summaryId, ct);
        // FG-7: Paylaşılan özeti, paylaşım kurallarına göre erişebilen kullanıcılar da görebilir
        if (summary is null ||
            (summary.OwnerId != userId &&
             (_sharedAccess is null ||
              !await _sharedAccess.CanViewAsync(userId, SharedContentType.Summary, summary.Id, summary.OwnerId, ct))))
            throw new NotFoundException("Özet bulunamadı.");

        return new SummaryDto(
            summary.Id,
            summary.DocumentId,
            null,
            summary.Length,
            summary.Content,
            summary.CreatedAt);
    }
}
