using Microsoft.EntityFrameworkCore;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.API.BackgroundJobs;

/// <summary>
/// FG-3: Uzun bölümlerin ilk parçadan sonraki ses parçalarını arka planda sırayla üretir.
/// Oynatıcı ilk parçayı çalarken kalan parçalar hazırlanır.
/// </summary>
public class AudioPartWorker : BackgroundService
{
    private readonly IAudioPartQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AudioPartWorker> _logger;

    public AudioPartWorker(IAudioPartQueue queue, IServiceScopeFactory scopeFactory, ILogger<AudioPartWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Ses parçası üretim servisi başladı.");

        await foreach (var job in _queue.DequeueAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var tts = scope.ServiceProvider.GetRequiredService<ITtsService>();
                await tts.SynthesizeTextAudioAsync(job.DocumentId, job.Text, job.Voice, job.Speed, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (DbUpdateException ex)
            {
                // Aynı parça başka bir istekte üretilip kaydedildiyse benzersiz indeks çakışması beklenen bir durumdur
                _logger.LogDebug(ex, "Ses parçası zaten kaydedilmiş: {Key}", job.Key);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Ses parçası üretilemedi: {Key}", job.Key);
            }
            finally
            {
                _queue.Complete(job.Key);
            }
        }
    }
}
