using System.Threading.Channels;
using DersAsistani.Business.Abstract;

namespace DersAsistani.Business.TextProcessing;

/// <summary>İşlenmeyi bekleyen belge kimliklerinin bellek içi kuyruğu.</summary>
public sealed class DocumentProcessingQueue
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(new UnboundedChannelOptions { SingleReader = true });

    public ValueTask EnqueueAsync(Guid documentId, CancellationToken ct = default) => _channel.Writer.WriteAsync(documentId, ct);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

/// <summary>
/// <see cref="IAiProcessingClient"/>'ın backend içi uygulaması: belgeyi dış servise göndermek yerine
/// kuyruğa ekler; <see cref="DocumentProcessingWorker"/> arka planda işler. Yükleme isteği beklemeden döner.
/// </summary>
public sealed class InProcessAiProcessingClient(DocumentProcessingQueue queue) : IAiProcessingClient
{
    public async Task<bool> RequestDocumentProcessingAsync(Guid documentId, string storagePath, CancellationToken ct = default)
    {
        await queue.EnqueueAsync(documentId, ct);
        return true;
    }
}
