using DersAsistani.Business.Abstract;
using DersAsistani.DataAccess.Repositories.Abstract;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DersAsistani.Business.TextProcessing;

/// <summary>
/// Kuyruktaki belgeleri sırayla işler: dosyayı okur, metni ve konu ağacını çıkarır, sonucu kaydeder
/// (Uploaded/Processing → Ready / Failed). Uygulama yeniden başlarsa "Processing" durumunda kalmış belgeler
/// açılışta tekrar kuyruğa alınır.
/// </summary>
public sealed class DocumentProcessingWorker(
    DocumentProcessingQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<DocumentProcessingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeueUnfinishedAsync(stoppingToken);

        await foreach (var documentId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(documentId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Belge {DocumentId} işlenirken hata oluştu.", documentId);
            }
        }
    }

    /// <summary>Tek bir belgeyi işler. Testlerden doğrudan çağrılabilir.</summary>
    internal async Task ProcessAsync(Guid documentId, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var documents = scope.ServiceProvider.GetRequiredService<IDocumentRepository>();
        var storage = scope.ServiceProvider.GetRequiredService<IFileStorage>();
        var processor = scope.ServiceProvider.GetRequiredService<IDocumentTextProcessor>();
        var documentService = scope.ServiceProvider.GetRequiredService<IDocumentService>();

        var document = await documents.GetByIdAsync(documentId, ct);
        if (document is null)
            return; // işlenmeyi beklerken silinmiş

        ProcessingResultRequest result;
        try
        {
            await using var file = await storage.OpenReadAsync(document.StoragePath, ct);
            result = processor.Process(file, document.FileType);
        }
        catch (FileNotFoundException)
        {
            result = new ProcessingResultRequest(false, "Belge dosyası sunucuda bulunamadı. Lütfen yeniden yükleyin.", null);
        }

        await documentService.ApplyProcessingResultAsync(documentId, result, ct);
        logger.LogInformation("Belge {DocumentId} işlendi: {Status}", documentId, result.Success ? "Ready" : "Failed");
    }

    private async Task RequeueUnfinishedAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var documents = scope.ServiceProvider.GetRequiredService<IDocumentRepository>();
            var pending = await documents.ListAsync(d => d.Status == DocumentStatus.Processing, ct);
            foreach (var document in pending)
                await queue.EnqueueAsync(document.Id, ct);
            if (pending.Count > 0)
                logger.LogInformation("{Count} yarım kalmış belge yeniden kuyruğa alındı.", pending.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Yarım kalmış belgeler kuyruğa alınamadı.");
        }
    }
}
