using System.Collections.Concurrent;
using System.Threading.Channels;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.Business.Services;

/// <summary>FG-3: Bellek içi ses parçası kuyruğu; aynı parçanın aynı anda iki kez sentezlenmesini engeller.</summary>
public sealed class AudioPartQueue : IAudioPartQueue
{
    private readonly ConcurrentDictionary<string, byte> _inProgress = new();
    private readonly Channel<AudioPartJob> _channel = Channel.CreateBounded<AudioPartJob>(new BoundedChannelOptions(1000)
    {
        FullMode = BoundedChannelFullMode.Wait,
        SingleReader = true
    });

    public bool TryBegin(string key) => _inProgress.TryAdd(key, 0);

    public void Complete(string key) => _inProgress.TryRemove(key, out _);

    public bool IsInProgress(string key) => _inProgress.ContainsKey(key);

    public async ValueTask<bool> EnqueueAsync(AudioPartJob job, CancellationToken ct = default)
    {
        if (!TryBegin(job.Key)) return false;

        try
        {
            await _channel.Writer.WriteAsync(job, ct);
            return true;
        }
        catch
        {
            Complete(job.Key);
            throw;
        }
    }

    public IAsyncEnumerable<AudioPartJob> DequeueAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
