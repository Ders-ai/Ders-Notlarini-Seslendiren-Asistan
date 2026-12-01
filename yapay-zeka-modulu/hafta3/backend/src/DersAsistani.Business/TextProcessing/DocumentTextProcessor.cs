using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Enums;
using Microsoft.Extensions.Logging;

namespace DersAsistani.Business.TextProcessing;

/// <summary>Belge dosyasını metne ve konu ağacına dönüştürür.</summary>
public interface IDocumentTextProcessor
{
    ProcessingResultRequest Process(Stream content, DocumentFileType fileType);
}

/// <summary>
/// Metin çıkarma + konu ağacı hattı. Sonuç, Python servisinin geri çağrısıyla aynı biçimdedir
/// (<see cref="ProcessingResultRequest"/>); böylece <c>DocumentService.ApplyProcessingResultAsync</c>
/// iki yol için de değişmeden kullanılır.
/// </summary>
public sealed class DocumentTextProcessor(IEnumerable<ITextExtractor> extractors, ILogger<DocumentTextProcessor> logger)
    : IDocumentTextProcessor
{
    public const string NoTextError =
        "Belgede okunabilir metin bulunamadı. Taranmış (görüntü) PDF'ler desteklenmiyor; metin seçilebilen bir PDF veya Word dosyası yükleyin.";

    public ProcessingResultRequest Process(Stream content, DocumentFileType fileType)
    {
        var extractor = extractors.FirstOrDefault(e => e.FileType == fileType);
        if (extractor is null)
            return Fail($"{fileType} türü için metin çıkarıcı tanımlı değil.");

        try
        {
            var extracted = extractor.Extract(content);
            if (!extracted.HasText)
                return Fail(NoTextError);

            var sections = SectionTreeBuilder.Build(extracted);
            return new ProcessingResultRequest(true, null, sections);
        }
        catch (DocumentExtractionException ex)
        {
            logger.LogWarning(ex, "Belge işlenemedi: {Reason}", ex.Message);
            return Fail(ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Metin çıkarma sırasında beklenmeyen hata.");
            return Fail("Belge işlenirken beklenmeyen bir hata oluştu. Lütfen tekrar deneyin.");
        }
    }

    private static ProcessingResultRequest Fail(string error) => new(false, error, null);
}
