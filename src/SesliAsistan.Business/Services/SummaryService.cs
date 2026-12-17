using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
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
    public const string TextRankSource = "TextRank";

    /// <summary>Aynı bölüm ve uzunluk için aynı anda gelen iki istek yapay zekâya iki kez gitmesin.</summary>
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> UretimKilitleri = new();

    private readonly ISummaryRepository _summaries;
    private readonly IDocumentRepository _documents;
    private readonly IGenericRepository<DocumentSection> _sections;
    private readonly ITextRankSummarizer _summarizer;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<SummaryService> _logger;
    private readonly ISharedContentAccess? _sharedAccess;
    private readonly ITitleAwareSummarizer? _titleAwareSummarizer;
    private readonly IGenerativeSummarizer? _generativeSummarizer;

    public SummaryService(
        ISummaryRepository summaries,
        IDocumentRepository documents,
        IGenericRepository<DocumentSection> sections,
        ITextRankSummarizer summarizer,
        IUnitOfWork uow,
        ILogger<SummaryService> logger,
        ISharedContentAccess? sharedAccess = null,
        ITitleAwareSummarizer? titleAwareSummarizer = null,
        IGenerativeSummarizer? generativeSummarizer = null)
    {
        _generativeSummarizer = generativeSummarizer;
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

        // Yapay zekâ özeti (Groq) kayıtlıysa önce o denenir. Önbellek anahtarı bölüm + uzunluk + bölüm metninin
        // hash'idir; üretilen metin her seferinde farklı olabileceği için FindSameAsync burada kullanılamaz.
        if (_generativeSummarizer is not null && !string.IsNullOrWhiteSpace(section.Content))
        {
            var hash = ContentHash(section.Content);
            var kilit = UretimKilitleri.GetOrAdd($"{userId:N}:{sectionId:N}:{length}", _ => new SemaphoreSlim(1, 1));
            await kilit.WaitAsync(ct);
            try
            {
                var cached = await _summaries.FindGeneratedAsync(userId, documentId, sectionId, length, hash, ct);
                if (cached is not null)
                {
                    _logger.LogInformation("Yapay zekâ özeti önbellekten döndü: {SummaryId}", cached.Id);
                    return ToDto(cached, sectionId);
                }

                var generated = await _generativeSummarizer.TrySummarizeAsync(section.Content, section.Title, length, ct);
                if (generated is not null && !string.IsNullOrWhiteSpace(generated.Content))
                {
                    var created = new Summary
                    {
                        DocumentId = documentId,
                        OwnerId = userId,
                        SectionId = sectionId,
                        Length = length,
                        Content = generated.Content,
                        Source = generated.Source,
                        SourceHash = hash,
                        Privacy = PrivacyLevel.Private
                    };
                    await _summaries.AddAsync(created, ct);
                    await _uow.SaveChangesAsync(ct);
                    _logger.LogInformation("{Source} özeti oluşturuldu: Belge {DocId}, Bölüm {SecId}, Uzunluk: {Len}",
                        generated.Source, documentId, sectionId, length);
                    return ToDto(created, sectionId);
                }
            }
            finally
            {
                kilit.Release();
            }
        }

        // Yedek: TextRank. Başlığı kullanan özetleyici kayıtlıysa (yapay zekâ modülü) o tercih edilir.
        var summaryText = _titleAwareSummarizer?.Summarize(section.Content, section.Title, length)
                          ?? _summarizer.Summarize(section.Content, length);

        // FG-4: Aynı bölüm aynı uzunlukta tekrar istendiğinde yeni kayıt açılmaz, mevcut özet döner.
        // Özet metni aynı kaldığı için seslendirmesi de ses önbelleğinden gelir.
        // TextRank kaydına SourceHash yazılmaz: yapay zekâ önbelleği sayılmaz, sonraki istekte Groq yeniden denenir.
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
                SectionId = sectionId,
                Length = length,
                Content = summaryText,
                Source = TextRankSource,
                Privacy = PrivacyLevel.Private
            };

            await _summaries.AddAsync(summary, ct);
            await _uow.SaveChangesAsync(ct);

            _logger.LogInformation("Özet oluşturuldu: Belge {DocId}, Bölüm {SecId}, Uzunluk: {Len}",
                documentId, sectionId, length);
        }

        return ToDto(summary, sectionId);
    }

    private static SummaryDto ToDto(Summary s, Guid? sectionId) =>
        new(s.Id, s.DocumentId, sectionId ?? s.SectionId, s.Length, s.Content, s.CreatedAt);

    /// <summary>Bölüm metninin SHA-256 özeti (hex, 64 karakter). Metin değişirse özet yeniden üretilir.</summary>
    public static string ContentHash(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));

    public async Task<SummaryDto> GetSummaryAsync(Guid userId, Guid summaryId, CancellationToken ct = default)
    {
        var summary = await _summaries.GetByIdAsync(summaryId, ct);
        // FG-7: Paylaşılan özeti, paylaşım kurallarına göre erişebilen kullanıcılar da görebilir
        if (summary is null ||
            (summary.OwnerId != userId &&
             (_sharedAccess is null ||
              !await _sharedAccess.CanViewAsync(userId, SharedContentType.Summary, summary.Id, summary.OwnerId, ct))))
            throw new NotFoundException("Özet bulunamadı.");

        return ToDto(summary, null);
    }
}
