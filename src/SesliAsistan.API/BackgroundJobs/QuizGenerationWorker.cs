using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.API.BackgroundJobs;

/// <summary>
/// FG-6: Kuyruktaki test üretim işlerini arka planda sırayla yürütür. Groq'un dakikalık istek sınırı
/// nedeniyle işler tek tek işlenir; istemci testin durumunu GET /api/v1/quizzes/{id} ile izler.
/// </summary>
public class QuizGenerationWorker : BackgroundService
{
    private readonly IQuizGenerationQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<QuizGenerationWorker> _logger;

    public QuizGenerationWorker(
        IQuizGenerationQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<QuizGenerationWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Test üretim servisi başladı.");

        await foreach (var job in _queue.DequeueAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var quizzes = scope.ServiceProvider.GetRequiredService<IQuizService>();
                await quizzes.GenerateQuestionsAsync(job.QuizId, job.QuestionCount, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Test üretim kuyruğunda hata: {QuizId}", job.QuizId);
            }
        }
    }
}
