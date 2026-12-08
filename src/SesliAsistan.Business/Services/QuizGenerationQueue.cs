using System.Threading.Channels;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.Business.Services;

/// <summary>FG-6: Bellek içi test üretim kuyruğu (belge işleme kuyruğuyla aynı yapı).</summary>
public class QuizGenerationQueue : IQuizGenerationQueue
{
    private readonly Channel<QuizGenerationJob> _channel = Channel.CreateBounded<QuizGenerationJob>(new BoundedChannelOptions(500)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true
    });

    public ValueTask EnqueueAsync(QuizGenerationJob job, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(job, ct);

    public IAsyncEnumerable<QuizGenerationJob> DequeueAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}
